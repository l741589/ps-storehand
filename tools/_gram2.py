import io

p = r"D:\Git\dsh\ps-storage-task\docs\SCRIPT_SPEC.md"
with io.open(p, encoding="utf-8", newline="") as f:
    text = f.read()

old_grammar = """stmt       := takeStmt | putStmt | forgetStmt | pourStmt

takeStmt   := "take" [count ["per"]] [selector] ["where" cond]
              ["order" "by" key ["asc" | "desc"]] "from" addrList ["with" cond]
putStmt    := "put"  [count ["per"]] [selector] ["where" cond]
              "to" addrList ["with" cond] [slotClause] ["overflow" ("skip" | "stop")]
forgetStmt := "forget"
pourStmt   := "pour" "from" addrList ["with" cond] "to" addrList ["with" cond]
"""

new_grammar = """stmt       := takeStmt | putStmt | forgetStmt | pourStmt
            | verbStmt | withinStmt

itemRef    := [selector] ["where" cond] ["from" addrList]

verbStmt   := ("activate" | "toggle" | "unload") itemRef
            | "pin" itemRef ("on" | "off")
            | "use" itemRef "on" itemRef

takeStmt   := "take" [count ["per"]] [selector] ["where" cond]
              ["order" "by" key ["asc" | "desc"]] ["from" addrList]
              ["to" addrList [slotClause]]
putStmt    := "put"  [count ["per"]] [selector] ["where" cond]
              "to" addrList [slotClause] ["overflow" ("skip" | "stop")]
forgetStmt := "forget"
pourStmt   := "pour" pourOperand "into" pourOperand
pourOperand:= "faucet" | "drain" | itemRef
withinStmt := "within" addrList "do" stmt* "end"
"""

assert old_grammar in text
text = text.replace(old_grammar, new_grammar, 1)

old_addr = "addr       := [addrCore] selMod* [pane]"
new_addr = 'addr       := [addrCore] selMod* [pane] ["with" cond]'
assert old_addr in text
text = text.replace(old_addr, new_addr, 1)

# §6.1：with 属于地址
old_with = """**容器条件 `with`**：地址后面可以跟 `with <条件>`，筛选容器自身："""
new_with = """**容器条件 `with`**：`with` 是**地址的一部分**，紧跟在它修饰的那个地址后面，筛选容器自身："""
assert old_with in text
text = text.replace(old_with, new_with, 1)

old_scope = "`with` 作用于整个地址列表：列表里的每个容器都必须满足。"
new_scope = """`with` 只属于**紧挨着它的那个地址**：`from a, b with X` 只约束 `b`；要让多个地址都受约束，每个地址各写一次。

```
from back with free >= 2, back_counter   -- with 只约束 back
```"""
assert old_scope in text
text = text.replace(old_scope, new_scope, 1)

with io.open(p, "w", encoding="utf-8", newline="") as f:
    f.write(text)

print("ok")
