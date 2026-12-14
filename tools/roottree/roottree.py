#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
roottree.py — 导出《Probably Stolen》当前场景的根 / 容器 / 标签页 / 物品完整树。

数据来源：游戏内 ModDevBridge MCP（默认 127.0.0.1:18774/mcp）。
只依赖 Python 3.8+ 标准库；不需要 agent、不需要安装任何包。

默认自动读取：
    %LOCALAPPDATA%\\ModDevBridgeNext\\.runtime\\connection.json
的 mcpUrl；如果读不到，回退 http://127.0.0.1:18774/mcp。

输出（默认 ./roottree-out）：
    tree.txt         完整树，每个物品实例一行，不折叠
    items.tsv        每个物品实例一行（含路径 / uid / 类型 / pane）
    containers.tsv   每个容器实例一行（含 uid / 标签页 / content_tabs）
    roots.json       原始条目 + 完整 details（含 item tags，供二次处理）
    meta.json        世界 / 存档 / 生成参数 / 计数

注意：
- 桥接只暴露 12 个根，不含 faucet / drain / cassette_player。
- 桥接的 ancestorContainers 只给容器 item id，不给容器实例 uid；
  同名容器实例在树中合并，精确实例见 containers.tsv。
- 标签页（tab）来自容器物品的 STORAGE_TAB_NAMES_STRING 标签；
  桥接不暴露“每个 tab 的独立 inventory”，因此 item 的 tab 归属通常无法确定，
  树里只显示容器级 tabs，不伪造 item→tab。
"""

import argparse
import csv
import json
import os
import re
import sys
import time
import urllib.error
import urllib.request
from collections import OrderedDict

DEFAULT_ROOTS = [
    "inv", "back", "back_counter", "front", "doc", "showcase",
    "trash", "trashcan", "hidden", "afterhours",
    "vending_machine", "vending_fountain",
]

ROOT_META = {
    "inv": ("invElement", "GameGridInventory 24×10", "随身/背包主网格"),
    "back": ("backInvinvElement", "GameGridInventory 18×4", "后仓柜台"),
    "back_counter": ("backInvinvElementCounter", "GameGridInventory 18×4", "无窗口；inventor 的 back 临时缓冲"),
    "front": ("frontInvinvElement", "GameGridInventory 18×4", "前台；store_closed 默认不含"),
    "doc": ("docInvElement（槽）→ dossier.contentWindow.child", "GameSlotInventory → GameGridInventory 10×10", "档案箱家具内部"),
    "showcase": ("showcaseElement", "GameGridInventory 7×5", "展示柜"),
    "trash": ("trashInvElement（槽）→ trashcan.contentWindow.child", "GameSlotInventory → GameGridInventory 10×10 / 升级 17×10", "垃圾桶家具内部；不是 trashcanInvElement"),
    "trashcan": ("trashcanInvElement", "GameGridInventory（读档后可能失效）", "实机为空，不可作为存储/判升级"),
    "hidden": ("hiddenElement", "GameGridInventory 2×2", "暗格"),
    "afterhours": ("afterhourWindow", "PixelWindow（ground / pocket1 / backpack / pocket2）", "店内隐藏；当前为空"),
    "vending_machine": ("vendingMachineElement（槽）→ vending_machine.contentWindow.child", "GameSlotInventory → 机器内部", "打烊默认不含"),
    "vending_fountain": ("vendingFountainElement（槽）→ vending_fountain.contentWindow.child", "GameSlotInventory → 机器内部", "打烊默认不含"),
}

STRUCT_TAGS = {
    "CONTAINER_TAG", "BACKPACK_TAG", "STORAGE", "MACHINE",
    "FRIDGE_TAG", "PRE_CONTAINER_TAG",
}

# 仅对已静态核实的机器补 tab 名（MCP 没有暴露 panel role）。
STATIC_TABS = {
    "fridge": ["power", "chill", "freeze"],
}
STATIC_PANES = {
    "afterhours": ["ground 12×9", "pocket1 1格", "backpack 3×3", "pocket2 1格"],
}


def eprint(*args, **kwargs):
    print(*args, file=sys.stderr, **kwargs)


class McpError(RuntimeError):
    pass


class McpClient:
    def __init__(self, url, timeout=90):
        self.url = url
        self.timeout = timeout
        self.session = None
        self.next_id = 1

    def _post(self, payload):
        data = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        headers = {
            "Content-Type": "application/json",
            "Accept": "application/json, text/event-stream",
        }
        if self.session:
            headers["mcp-session-id"] = self.session
        req = urllib.request.Request(self.url, data=data, headers=headers, method="POST")
        try:
            with urllib.request.urlopen(req, timeout=self.timeout) as resp:
                text = resp.read().decode("utf-8", "replace")
                sid = resp.headers.get("mcp-session-id")
                ctype = resp.headers.get("content-type", "")
                if sid:
                    self.session = sid
                return text, ctype
        except urllib.error.HTTPError as e:
            body = e.read().decode("utf-8", "replace")[:1500]
            raise McpError("HTTP %s from %s: %s" % (e.code, self.url, body))
        except urllib.error.URLError as e:
            raise McpError("无法连接 %s：%s（游戏是否运行 / ModDevBridge 是否启用？）" % (self.url, e.reason))

    @staticmethod
    def _parse(text, ctype):
        if not text.strip():
            return None
        if "application/json" in ctype or text.lstrip().startswith("{"):
            return json.loads(text)
        out = None
        for line in text.splitlines():
            line = line.strip()
            if line.startswith("data:"):
                raw = line[5:].strip()
                if raw and raw != "[DONE]":
                    out = json.loads(raw)
        return out

    def initialize(self):
        payload = {
            "jsonrpc": "2.0",
            "id": self.next_id,
            "method": "initialize",
            "params": {
                "protocolVersion": "2025-06-18",
                "capabilities": {},
                "clientInfo": {"name": "roottree", "version": "1.0"},
            },
        }
        self.next_id += 1
        text, ctype = self._post(payload)
        msg = self._parse(text, ctype)
        if not msg or "error" in msg:
            raise McpError("MCP initialize 失败：%s" % (msg,))
        try:
            self._post({"jsonrpc": "2.0", "method": "notifications/initialized"})
        except Exception:
            pass

    def call(self, name, args):
        payload = {
            "jsonrpc": "2.0",
            "id": self.next_id,
            "method": "tools/call",
            "params": {"name": name, "arguments": args},
        }
        self.next_id += 1
        text, ctype = self._post(payload)
        msg = self._parse(text, ctype)
        if msg is None:
            raise McpError("MCP 返回为空：%s" % name)
        if "error" in msg:
            raise McpError("MCP 错误 %s：%s" % (name, msg["error"]))
        result = msg.get("result") or {}
        if isinstance(result, dict) and result.get("structuredContent") is not None:
            res = result["structuredContent"]
        elif isinstance(result, dict) and result.get("content"):
            parts = result.get("content") or []
            if parts and parts[0].get("type") == "text":
                try:
                    res = json.loads(parts[0].get("text", ""))
                except Exception:
                    res = {"ok": True, "text": parts[0].get("text", "")}
            else:
                res = result
        else:
            res = result
        if isinstance(res, dict) and res.get("ok") is False:
            err = res.get("error") or {}
            raise McpError("工具 %s 失败：%s" % (name, err.get("message") or err))
        return res


def discover_url(explicit):
    if explicit:
        return explicit
    local = os.environ.get("LOCALAPPDATA") or os.path.join(os.path.expanduser("~"), "AppData", "Local")
    path = os.path.join(local, "ModDevBridgeNext", ".runtime", "connection.json")
    try:
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
        url = data.get("mcpUrl") or ""
        if url:
            return url
    except Exception:
        pass
    return "http://127.0.0.1:18774/mcp"


def tag_entries(item):
    return ((item.get("tags") or {}).get("entries") or [])


def tags_enabled(item):
    return [t.get("key") for t in tag_entries(item) if t.get("enabled")]


def tabs_of(item):
    """容器声明的标签页（tab）名；优先 STORAGE_TAB_NAMES_STRING，其次已核实静态表。"""
    names = []
    for t in tag_entries(item):
        if t.get("enabled") and t.get("key") == "STORAGE_TAB_NAMES_STRING" and t.get("string"):
            for raw in str(t["string"]).replace("\r", "\n").split("\n"):
                raw = raw.strip()
                if raw and raw not in names:
                    names.append(raw)
    if names:
        return names
    static = STATIC_TABS.get(item.get("itemId") or "")
    return list(static) if static else []


def tabs_source_of(item):
    for t in tag_entries(item):
        if t.get("enabled") and t.get("key") == "STORAGE_TAB_NAMES_STRING" and t.get("string"):
            return "tag"
    return "static" if (item.get("itemId") in STATIC_TABS) else ""


def content_tabs_of(item):
    for t in tag_entries(item):
        if t.get("enabled") and t.get("key") == "CONTENT_TABS_STRING":
            return t.get("string") or ""
    return ""


def chain_of(item):
    """容器 item id，innermost -> outermost。"""
    out = []
    for a in ((item.get("semantics") or {}).get("ancestorContainers") or []):
        if a.get("type") and "GameItem" in a.get("type") and a.get("id"):
            out.append(a.get("id"))
    return out


def is_container(item, chain_ids):
    t = set(tags_enabled(item))
    return bool(t & STRUCT_TAGS) or item.get("itemId") in chain_ids


def types_of(item):
    return item.get("itemTypes") or []


def ordered_unique(items):
    out = []
    for x in items:
        if x not in out:
            out.append(x)
    return out


class Node:
    def __init__(self, kind, key):
        self.kind = kind          # root | container | pane | leaf
        self.key = key            # root name / container id / pane name / uid
        self.children = []
        self.child_map = {}
        self.container_items = [] # 容器实例（完整 details）
        self.leaf_item = None     # leaf = 单件物品
        self.pane_name = None

    def child(self, kind, key):
        k = (kind, key)
        if k not in self.child_map:
            n = Node(kind, key)
            self.child_map[k] = n
            self.children.append(n)
        return self.child_map[k]

    def leaf_items(self):
        if self.kind == "leaf":
            return [self.leaf_item] if self.leaf_item else []
        out = []
        for c in self.children:
            out.extend(c.leaf_items())
        return out

    def item_count(self):
        """树中出现的物品实例数（容器本身也算一件）。"""
        n = len(self.container_items) if self.kind == "container" else 0
        if self.kind == "leaf" and self.leaf_item:
            n += 1
        for c in self.children:
            n += c.item_count()
        return n

    def descendants_count(self):
        return sum(c.item_count() for c in self.children)


def build_tree(root, items):
    chain_ids = set()
    for it in items:
        chain_ids.update(chain_of(it))

    pane_lookup = {}
    for it in items:
        if it.get("itemId") in chain_ids:
            path = tuple(reversed(chain_of(it))) + (it.get("itemId"),)
            pane_lookup[(path, it.get("itemId"))] = it.get("_parentInventory") or None

    node = Node("root", root)
    for it in items:
        chain = chain_of(it)
        path = list(reversed(chain))  # outer -> inner
        cur = node
        for i, cid in enumerate(path):
            if i > 0:
                key = (tuple(path[:i + 1]), cid)
                pane = pane_lookup.get(key) or "内部栏"
                cur = cur.child("pane", pane)
            cur = cur.child("container", cid)
        if path:
            pane = cur.child("pane", it.get("_parentInventory") or "内部栏")
        else:
            pane = cur
        if is_container(it, chain_ids):
            c = pane.child("container", it.get("itemId"))
            c.container_items.append(it)
        else:
            uid = it.get("nativeUniqueId")
            leaf = pane.child("leaf", str(uid))
            leaf.leaf_item = it
    # 店内 afterhours 面板为空，也把静态 tab/栏位列出来
    for pane_name in STATIC_PANES.get(root, []):
        node.child("pane", pane_name)
    return node


def sort_tree(node):
    order = {"container": 0, "pane": 1, "leaf": 2}

    def key(n):
        if n.kind == "leaf":
            try:
                return (2, 0, int(n.key))
            except Exception:
                return (2, 1, n.key)
        return (order.get(n.kind, 9), -n.item_count(), n.key)

    node.children.sort(key=key)
    for c in node.children:
        sort_tree(c)


def container_tabs(node):
    """容器节点所有实例的 tab；返回 [(instance, tabs), ...]。"""
    return [(it, tabs_of(it)) for it in node.container_items]


def container_tabs_union(node):
    names = []
    for _, tabs in container_tabs(node):
        for x in tabs:
            if x not in names:
                names.append(x)
    return names


def fmt_uids(uids):
    uids = [str(x) for x in uids]
    if not uids:
        return "-"
    return ",".join(uids)


def render(node, prefix="", last=True, depth=0, lines=None):
    if lines is None:
        lines = []
    conn = "" if depth == 0 else ("└─ " if last else "├─ ")
    lines.append(prefix + conn + label_of(node))
    if depth == 0:
        child_prefix = ""
    else:
        child_prefix = prefix + ("   " if last else "│  ")
    for i, c in enumerate(node.children):
        render(c, child_prefix, i == len(node.children) - 1, depth + 1, lines)
    return lines


def label_of(node):
    if node.kind == "root":
        member, kind, _note = ROOT_META.get(node.key, ("?", "?", ""))
        direct = 0
        for c in node.children:
            if c.kind == "container":
                direct += len(c.container_items)
            elif c.kind == "leaf":
                direct += 1
        return "%s  [%s]  — 直接 %d 件 / 递归 %d 件" % (
            node.key, kind, direct, node.item_count())
    if node.kind == "container":
        items = node.container_items
        first = items[0] if items else {}
        name = first.get("displayName") or node.key
        uids = [it.get("nativeUniqueId") for it in items if it.get("nativeUniqueId") is not None]
        tabs_u = container_tabs_union(node)
        tabs_s = "  tabs=[" + "/".join(tabs_u) + "]" if tabs_u else ""
        n = node.descendants_count()
        return "%s %s  uid=[%s]%s  (内部 %d 件)" % (
            node.key, name, fmt_uids(uids), tabs_s, n)
    if node.kind == "pane":
        return "栏位: %s  (%d 件)" % (node.key, node.descendants_count())
    if node.kind == "leaf":
        it = node.leaf_item or {}
        types = ",".join(types_of(it))
        return "%s %s  uid=%s  id=%s  count=%s  owned=%s  types=[%s]" % (
            it.get("itemId", "?"), it.get("displayName", ""),
            it.get("nativeUniqueId", "?"), it.get("itemId", "?"),
            it.get("unitCount", 1), it.get("owned"), types)
    return node.key


def iter_items(node):
    if node.kind == "leaf" and node.leaf_item:
        yield node.leaf_item
    for c in node.children:
        yield from iter_items(c)


def iter_containers(node, cpath=None, ppath=None):
    if cpath is None:
        cpath = []
    if ppath is None:
        ppath = []
    for c in node.children:
        if c.kind == "container":
            yield c, cpath + [c.key], ppath
            yield from iter_containers(c, cpath + [c.key], [])
        elif c.kind == "pane":
            yield from iter_containers(c, cpath, ppath + [c.key])


def iter_leaves(node, cpath=None, ppath=None):
    if cpath is None:
        cpath = []
    if ppath is None:
        ppath = []
    for c in node.children:
        if c.kind == "container":
            yield from iter_leaves(c, cpath + [c.key], [])
        elif c.kind == "pane":
            yield from iter_leaves(c, cpath, ppath + [c.key])
        elif c.kind == "leaf" and c.leaf_item:
            yield c.leaf_item, cpath, ppath


def path_string(path):
    return " > ".join(path) if path else "—"


def export_text(root_nodes, out_dir, meta):
    lines = []
    lines.append("# roottree 完整导出（每个物品实例一行，不折叠）")
    lines.append("# %s" % meta["generated"])
    lines.append("# saveSlot=%s day=%s world=%s scene=%s" % (
        meta["status"].get("saveSlot"), meta["status"].get("day"),
        meta["status"].get("worldId"), meta["status"].get("scene")))
    lines.append("# 说明：同名容器实例在树中合并（uid 列全部列出）；每个实例的 tabs 见 containers.tsv；每个物品一行见 items.tsv。")
    lines.append("# tree.txt 的每个 leaf 是一件独立物品；容器节点可能合并多个 uid 相同的实例，因此“物品属于哪个容器实例”无法在树中唯一标注。")
    lines.append("# 标签页（tabs）来自容器的 STORAGE_TAB_NAMES_STRING；fridge 使用已核实静态表；其他机器的 panel 名桥接未暴露。")
    lines.append("# 物品的 tab 归属桥接未暴露，故不伪造；每个容器实例的 tabs 见 containers.tsv。")
    lines.append("")
    for root, node in root_nodes:
        lines.extend(render(node))
        lines.append("")
    with open(os.path.join(out_dir, "tree.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    return len(lines)


def export_items(root_nodes, out_dir):
    path = os.path.join(out_dir, "items.tsv")
    rows = 0
    with open(path, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t", lineterminator="\n")
        w.writerow(["root", "container_path", "item_id", "uid", "display_name",
                    "unit_count", "owned", "item_types", "pane", "depth", "is_container", "tabs"])
        for root, node in root_nodes:
            # 容器实例
            for c, cpath, ppath in iter_containers(node):
                for it in c.container_items:
                    w.writerow([root, path_string(cpath), it.get("itemId"), it.get("nativeUniqueId"),
                                it.get("displayName"), it.get("unitCount"), it.get("owned"),
                                ",".join(types_of(it)), path_string(ppath) if ppath else "",
                                it.get("_depth"), 1, "|".join(tabs_of(it))])
                    rows += 1
            # 叶子物品（每件一行，不折叠）
            for it, cpath, ppath in iter_leaves(node):
                w.writerow([root, path_string(cpath), it.get("itemId"), it.get("nativeUniqueId"),
                            it.get("displayName"), it.get("unitCount"), it.get("owned"),
                            ",".join(types_of(it)), path_string(ppath) if ppath else "",
                            it.get("_depth"), 0, ""])
                rows += 1
    return rows


def export_containers(root_nodes, out_dir):
    path = os.path.join(out_dir, "containers.tsv")
    rows = 0
    with open(path, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t", lineterminator="\n")
        w.writerow(["root", "path", "container_id", "uid", "display_name", "unit_count",
                    "owned", "item_types", "tabs", "tabs_source", "content_tabs", "pane", "depth"])
        for root, node in root_nodes:
            for c, cpath, ppath in iter_containers(node):
                for it in c.container_items:
                    w.writerow([root, path_string(cpath), it.get("itemId"), it.get("nativeUniqueId"),
                                it.get("displayName"), it.get("unitCount"), it.get("owned"),
                                ",".join(types_of(it)), "|".join(tabs_of(it)), tabs_source_of(it),
                                content_tabs_of(it), path_string(ppath) if ppath else "",
                                it.get("_depth")])
                    rows += 1
    return rows


def collect(mcp, roots, url, args):
    status_res = mcp.call("get_game_status", {})
    status = status_res.get("result") if isinstance(status_res, dict) and "result" in status_res else status_res
    if not status.get("ready"):
        raise McpError("游戏未就绪（ready=false, mainMenu=%s）。请先载入存档，再重试。" % status.get("mainMenu"))
    world = status.get("worldId")
    data = {"status": status, "roots": OrderedDict()}
    for root in roots:
        eprint("[%s] 查询..." % root)
        items = []
        offset = 0
        total = None
        while True:
            res = mcp.call("query_items", {
                "scope": "store", "root": root, "recursive": True,
                "limit": 50, "offset": offset, "max_nodes": 10000, "max_depth": 64,
            })
            d = res.get("result") or {}
            page = d.get("entries") or []
            total = d.get("total")
            if total is None and not page:
                raise McpError("query_items(%s) 没有 total/entries；可能被输出限制截断。" % root)
            for e in page:
                ref = e.get("itemRef")
                det = mcp.call("get_item_details", {
                    "world_id": world, "item_ref": ref,
                    "include_semantics": True, "include_location": True,
                    "include_tags": True,
                })
                info = det.get("result") or {}
                info.setdefault("itemId", e.get("itemId"))
                info.setdefault("displayName", e.get("displayName"))
                info.setdefault("nativeUniqueId", e.get("nativeUniqueId"))
                info["_root"] = root
                info["_depth"] = e.get("depth")
                info["_parentInventory"] = e.get("parentInventory")
                items.append(info)
            offset += len(page)
            eprint("  %s: %s/%s" % (root, offset, total))
            if not page:
                break
            if total is not None and offset >= total:
                break
        data["roots"][root] = {"total": total, "items": items}
    return data


# ---------------------------------------------------------------------------
# GraphDump mode: exact runtime graph from Storehand's dev-only F8 dump.
# Schema: {schemaVersion, saveSlot, day, ... roots:[
#   {name, kind:"inventory"|"fixture"|"panels", storage:Element,
#    fixture:{uid,id,name}, panels:[{role,label,hidden,content:Element}]}
# ]}
# Element: inventory {items:[Item]} | panelRow {panels:[Panel]} | item {content?}
# ---------------------------------------------------------------------------

class GNode:
    def __init__(self, kind, label, item=None, meta=None):
        self.kind = kind
        self.label = label
        self.item = item
        self.meta = meta or {}
        self.children = []

    def add(self, node):
        self.children.append(node)
        return node

    def total_items(self):
        n = 1 if self.kind in ("item", "fixture") else 0
        for c in self.children:
            n += c.total_items()
        return n


def g_item_label(it):
    types = ",".join(it.get("itemTypes") or [])
    return "%s %s  uid=%s  id=%s  count=%s  owned=%s  types=[%s]" % (
        it.get("id", "?"), it.get("name", ""), it.get("uid", "?"),
        it.get("id", "?"), it.get("unitCount", 1), it.get("owned", "?"), types)


def g_fixture_label(it):
    return "%s %s  uid=%s" % (it.get("id", "?"), it.get("name", ""), it.get("uid", "?"))


def g_add_element(parent, el, depth=0):
    if not el:
        return
    kind = el.get("kind")
    if kind == "inventory":
        node = parent.add(GNode("inventory",
            "inventory [%s %sx%s]" % (el.get("type", "?"), el.get("width", 0), el.get("height", 0)),
            meta=el))
        for it in (el.get("items") or []):
            g_add_item(node, it, depth + 1)
        for st in (el.get("linkedStorages") or []):
            g_add_element(node, st, depth + 1)
    elif kind == "panelRow":
        node = parent.add(GNode("panelRow",
            "panelRow [%s] columns=%s panels=%s" % (
                el.get("type", "?"), el.get("columns", "?"), len(el.get("panels") or [])),
            meta=el))
        for p in (el.get("panels") or []):
            role = p.get("role") or ""
            label = p.get("label") or ""
            tab = node.add(GNode("tab", "tab [%s] %s%s" % (
                role, label, " (hidden)" if p.get("hidden") else ""), meta=p))
            g_add_element(tab, p.get("content"), depth + 1)
    elif kind == "tabs":
        node = parent.add(GNode("tabs",
            "tabs [%s] selected=%s count=%s" % (
                el.get("type", "?"), el.get("selected", "?"), el.get("count", "?")),
            meta=el))
        for p in (el.get("tabs") or []):
            cap = p.get("caption") or ""
            tab = node.add(GNode("tab", "tab [%s] %s%s" % (
                p.get("index", "?"), cap, " (selected)" if p.get("selected") else ""), meta=p))
            g_add_element(tab, p.get("content"), depth + 1)
    elif kind == "machineryContainer":
        node = parent.add(GNode("machineryContainer",
            "machineryContainer [%s] storages=%s" % (
                el.get("type", "?"), len(el.get("storages") or [])),
            meta=el))
        for st in (el.get("storages") or []):
            g_add_element(node, st, depth + 1)
    elif kind == "grid":
        node = parent.add(GNode("grid",
            "grid [%s] storages=%s" % (el.get("type", "?"), len(el.get("storages") or [])),
            meta=el))
        for st in (el.get("storages") or []):
            g_add_element(node, st, depth + 1)
    elif kind == "item":
        g_add_item(parent, el, depth)
    else:
        parent.add(GNode(kind or "element", "%s [%s]" % (kind or "element", el.get("type", "?")), meta=el))


def g_add_item(parent, it, depth=0):
    if not it:
        return
    node = parent.add(GNode("item", g_item_label(it), item=it, meta=it))
    g_add_element(node, it.get("content"), depth + 1)
    for st in (it.get("linkedStorages") or []):
        g_add_element(node, st, depth + 1)


def g_build_root(root):
    name = root.get("name", "?")
    kind = root.get("kind", "?")
    label = "%s  [%s]  member=%s" % (name, kind, root.get("member", "?"))
    if root.get("note"):
        label += "  — " + root["note"]
    node = GNode("root", label, meta=root)
    if not root.get("available"):
        node.add(GNode("note", "(unavailable / 未载入)"))
        return node
    if kind == "fixture":
        fx = root.get("fixture")
        if fx:
            node.add(GNode("fixture", "fixture " + g_fixture_label(fx), meta=fx))
        g_add_element(node, root.get("storage"))
    elif kind == "panels":
        for p in (root.get("panels") or []):
            role = p.get("role") or ""
            label = p.get("label") or ""
            tab = node.add(GNode("tab", "panel [%s] %s" % (role, label), meta=p))
            g_add_element(tab, p.get("content"))
    else:
        g_add_element(node, root.get("storage"))
    return node


def g_render(node, prefix="", last=True, depth=0, lines=None):
    if lines is None:
        lines = []
    conn = "" if depth == 0 else ("└─ " if last else "├─ ")
    label = node.label
    if node.kind == "root":
        label += "  — %d 件" % node.total_items()
    lines.append(prefix + conn + label)
    child_prefix = "" if depth == 0 else prefix + ("   " if last else "│  ")
    for i, c in enumerate(node.children):
        g_render(c, child_prefix, i == len(node.children) - 1, depth + 1, lines)
    return lines


def g_export_text(graph_roots, out_dir, meta):
    lines = []
    lines.append("# roottree graph 导出（GameGraphDump / 实际运行时 / 每个实例逐行，不折叠）")
    lines.append("# %s" % meta["generated"])
    lines.append("# saveSlot=%s day=%s scene=%s storeState=%s playerLocation=%s" % (
        meta.get("saveSlot"), meta.get("day"), meta.get("scene"),
        meta.get("storeState"), meta.get("playerLocation")))
    lines.append("# 来源: %s" % meta.get("source"))
    lines.append("# 每个 item 是一个实例；inventory / panelRow / tab 保留真实层级，同名容器不再合并。")
    lines.append("# GraphDump 覆盖 GameInventory / MachineryTabs；UI-only 物品（MemoArchiveItem、GridPixelElement 机器面板）可能不在 childItems 中。")
    lines.append("")
    for root in graph_roots:
        lines.extend(g_render(root))
        lines.append("")
    with open(os.path.join(out_dir, "tree.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    return len(lines)


def g_walk(node, root_name, inv_path, tab_path, depth, item_rows, container_rows):
    if node.kind == "inventory":
        el = node.meta
        inv2 = inv_path + ["%s[%sx%s]" % (el.get("type", "?"), el.get("width", 0), el.get("height", 0))]
        container_rows.append([root_name, "inventory", path_string(inv2),
                               el.get("type", ""), el.get("identifier", ""),
                               el.get("width", 0), el.get("height", 0),
                               "", "", node.total_items(), depth])
        for c in node.children:
            g_walk(c, root_name, inv2, tab_path, depth + 1, item_rows, container_rows)
    elif node.kind == "panelRow":
        el = node.meta
        container_rows.append([root_name, "panelRow", path_string(inv_path),
                               el.get("type", ""), "", 0, 0, "", "",
                               node.total_items(), depth])
        for c in node.children:
            g_walk(c, root_name, inv_path, tab_path, depth + 1, item_rows, container_rows)
    elif node.kind == "tabs":
        el = node.meta
        container_rows.append([root_name, "tabs", path_string(inv_path),
                               el.get("type", ""), "", 0, 0, "", "",
                               node.total_items(), depth])
        for c in node.children:
            g_walk(c, root_name, inv_path, tab_path, depth + 1, item_rows, container_rows)
    elif node.kind == "machineryContainer":
        el = node.meta
        container_rows.append([root_name, "machineryContainer", path_string(inv_path),
                               el.get("type", ""), "", 0, 0, "", "",
                               node.total_items(), depth])
        for c in node.children:
            g_walk(c, root_name, inv_path, tab_path, depth + 1, item_rows, container_rows)
    elif node.kind == "grid":
        el = node.meta
        container_rows.append([root_name, "grid", path_string(inv_path),
                               el.get("type", ""), "", 0, 0, "", "",
                               node.total_items(), depth])
        for c in node.children:
            g_walk(c, root_name, inv_path, tab_path, depth + 1, item_rows, container_rows)
    elif node.kind == "tab":
        p = node.meta
        cap = p.get("caption") or p.get("label") or ""
        role = p.get("role") or ""
        tab2 = tab_path + [cap]
        container_rows.append([root_name, "tab", path_string(inv_path),
                               "tab", role, 0, 0,
                               role, cap, node.total_items(), depth])
        for c in node.children:
            g_walk(c, root_name, inv_path, tab2, depth + 1, item_rows, container_rows)
    elif node.kind == "item":
        it = node.item
        item_rows.append([root_name, path_string(tab_path), path_string(inv_path),
                          it.get("id", ""), it.get("uid", ""), it.get("name", ""),
                          it.get("unitCount", 1), it.get("owned", ""),
                          ",".join(it.get("itemTypes") or []), depth,
                          1 if node.children else 0])
        for c in node.children:
            g_walk(c, root_name, inv_path + ["item:%s" % it.get("uid", "?")],
                   tab_path, depth + 1, item_rows, container_rows)
    else:
        for c in node.children:
            g_walk(c, root_name, inv_path, tab_path, depth + 1, item_rows, container_rows)


def g_export_tables(graph_roots, out_dir):
    item_rows = []
    container_rows = []
    for root in graph_roots:
        g_walk(root, root.meta.get("name", "?"), [], [], 0, item_rows, container_rows)

    with open(os.path.join(out_dir, "items.tsv"), "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t", lineterminator="\n")
        w.writerow(["root", "tab_path", "inventory_path", "item_id", "uid", "display_name",
                    "unit_count", "owned", "item_types", "depth", "has_content"])
        w.writerows(item_rows)

    with open(os.path.join(out_dir, "containers.tsv"), "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t", lineterminator="\n")
        w.writerow(["root", "kind", "path", "type", "identifier", "width", "height",
                    "tab_role", "tab_label", "items", "depth"])
        w.writerows(container_rows)
    return len(item_rows), len(container_rows)


def g_meta(graph):
    return {
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
        "source": "graphdump",
        "saveSlot": graph.get("saveSlot"),
        "day": graph.get("day"),
        "scene": graph.get("scene"),
        "storeState": graph.get("storeState"),
        "playerLocation": graph.get("playerLocation"),
        "isOutside": graph.get("isOutside"),
        "afterhourId": graph.get("afterhourId"),
        "gameVersion": graph.get("gameVersion"),
        "unityVersion": graph.get("unityVersion"),
    }


def run_graph_mode(args):
    try:
        with open(args.graph_json, encoding="utf-8") as f:
            graph = json.load(f)
    except Exception as e:
        eprint("错误：读取 --graph-json 失败：%s" % e)
        return 2
    if not isinstance(graph, dict) or not isinstance(graph.get("roots"), list):
        eprint("错误：graphdump JSON 缺少 roots 数组")
        return 2
    roots_filter = set(args.root or [])
    graph_roots = []
    for r in graph["roots"]:
        if roots_filter and r.get("name") not in roots_filter:
            continue
        graph_roots.append(g_build_root(r))
    if not graph_roots:
        eprint("错误：没有匹配的根")
        return 2

    out_dir = os.path.abspath(args.out)
    os.makedirs(out_dir, exist_ok=True)
    meta = g_meta(graph)
    meta["source"] = os.path.abspath(args.graph_json)
    meta["out"] = out_dir
    meta["roots"] = [r.meta.get("name") for r in graph_roots]
    meta["counts"] = {r.meta.get("name"): r.total_items() for r in graph_roots}

    written = []
    if args.format in ("all", "json"):
        with open(os.path.join(out_dir, "graph.json"), "w", encoding="utf-8") as f:
            json.dump(graph, f, ensure_ascii=False, indent=1)
        with open(os.path.join(out_dir, "meta.json"), "w", encoding="utf-8") as f:
            json.dump(meta, f, ensure_ascii=False, indent=1)
        written += ["graph.json", "meta.json"]
    if args.format in ("all", "tree"):
        n = g_export_text(graph_roots, out_dir, meta)
        written.append("tree.txt (%d 行)" % n)
    if args.format in ("all", "items", "containers"):
        ni, nc = g_export_tables(graph_roots, out_dir)
        if args.format in ("all", "items"):
            written.append("items.tsv (%d 行)" % ni)
        if args.format in ("all", "containers"):
            written.append("containers.tsv (%d 行)" % nc)

    print("输出目录: %s" % out_dir)
    for x in written:
        print("  " + x)
    print("世界: saveSlot=%s day=%s scene=%s" % (
        meta.get("saveSlot"), meta.get("day"), meta.get("scene")))
    print("件数: " + ", ".join("%s=%s" % (k, v) for k, v in meta["counts"].items()))
    return 0


def main(argv=None):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    if hasattr(sys.stderr, "reconfigure"):
        sys.stderr.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(
        description="从游戏内 ModDevBridge MCP 导出当前场景的根/容器/标签页/物品完整树。",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog="示例：\n  roottree.cmd\n  roottree.cmd --out D:\\dump --format all\n  roottree.cmd --graph-json \"...\\Mods\\Storehand\\graphdump.json\" --out D:\\exact\n  roottree.cmd --root inv --root doc\n")
    ap.add_argument("--url", default=None, help="MCP 地址；默认读 connection.json 或 127.0.0.1:18774/mcp")
    ap.add_argument("--from-json", default=None, help="离线模式：从之前保存的 roots.json 重新生成输出，不连游戏")
    ap.add_argument("--graph-json", default=None, help="GraphDump 模式：读取 Storehand F8 导出的 graphdump.json")
    ap.add_argument("--out", default="./roottree-out", help="输出目录（默认 ./roottree-out）")
    ap.add_argument("--root", action="append", default=None, help="只导出指定根，可重复")
    ap.add_argument("--format", default="all", choices=["all", "tree", "items", "containers", "json"],
                    help="输出内容（默认 all）")
    ap.add_argument("--timeout", type=int, default=90, help="HTTP 超时秒（默认 90）")
    ap.add_argument("--with-tags", action="store_true", help="在 roots.json 之外额外写 item_tags.tsv")
    args = ap.parse_args(argv)

    url = discover_url(args.url)
    roots = args.root or DEFAULT_ROOTS
    out_dir = os.path.abspath(args.out)
    os.makedirs(out_dir, exist_ok=True)

    if args.graph_json:
        if args.from_json:
            eprint("错误：--graph-json 与 --from-json 不能同时使用")
            return 2
        return run_graph_mode(args)

    if args.from_json:
        try:
            with open(args.from_json, encoding="utf-8") as f:
                raw = json.load(f)
        except Exception as e:
            eprint("错误：读取 --from-json 失败：%s" % e)
            return 2
        data = {
            "status": raw.get("status") or raw.get("world") or {},
            "roots": raw.get("roots") or {},
        }
        for root, info in data["roots"].items():
            for it in (info.get("items") or []):
                it.setdefault("_root", root)
        url = "offline:%s" % os.path.abspath(args.from_json)
        eprint("离线 JSON: %s" % args.from_json)
    else:
        eprint("MCP: %s" % url)
        mcp = McpClient(url, timeout=args.timeout)
        try:
            mcp.initialize()
            data = collect(mcp, roots, url, args)
        except McpError as e:
            msg = str(e)
            if "capacity" in msg.lower():
                eprint("错误：桥接操作容量已满（4096 个保留操作）。请重启游戏/桥接后再运行。")
            else:
                eprint("错误：%s" % e)
            return 2
        except KeyboardInterrupt:
            eprint("已取消")
            return 130

    root_nodes = []
    for root in roots:
        items = (data["roots"].get(root) or {}).get("items") or []
        node = build_tree(root, items)
        sort_tree(node)
        root_nodes.append((root, node))

    meta = {
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
        "url": url,
        "out": out_dir,
        "roots": roots,
        "status": data["status"],
        "counts": {root: len((data["roots"].get(root) or {}).get("items") or []) for root in roots},
    }

    written = []
    if args.format in ("all", "json"):
        with open(os.path.join(out_dir, "roots.json"), "w", encoding="utf-8") as f:
            json.dump(data, f, ensure_ascii=False, indent=1)
        with open(os.path.join(out_dir, "meta.json"), "w", encoding="utf-8") as f:
            json.dump(meta, f, ensure_ascii=False, indent=1)
        written += ["roots.json", "meta.json"]
    if args.format in ("all", "tree"):
        n = export_text(root_nodes, out_dir, meta)
        written.append("tree.txt (%d 行)" % n)
    if args.format in ("all", "items"):
        n = export_items(root_nodes, out_dir)
        written.append("items.tsv (%d 行)" % n)
    if args.format in ("all", "containers"):
        n = export_containers(root_nodes, out_dir)
        written.append("containers.tsv (%d 行)" % n)
    if args.with_tags:
        path = os.path.join(out_dir, "item_tags.tsv")
        with open(path, "w", encoding="utf-8", newline="") as f:
            w = csv.writer(f, delimiter="\t", lineterminator="\n")
            w.writerow(["root", "item_id", "uid", "display_name", "tags"])
            for root in roots:
                for it in (data["roots"].get(root) or {}).get("items") or []:
                    w.writerow([root, it.get("itemId"), it.get("nativeUniqueId"), it.get("displayName"),
                                ",".join(tags_enabled(it))])
        written.append("item_tags.tsv")

    print("输出目录: %s" % out_dir)
    for x in written:
        print("  " + x)
    print("世界: saveSlot=%s day=%s scene=%s" % (
        data["status"].get("saveSlot"), data["status"].get("day"), data["status"].get("scene")))
    print("件数: " + ", ".join("%s=%s" % (r, meta["counts"][r]) for r in roots))
    return 0


if __name__ == "__main__":
    sys.exit(main())
