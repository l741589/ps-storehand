using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    public enum DiagnosticSeverity
    {
        Warning = 0,
        Error = 1
    }

    /// <summary>
    /// One load-time diagnostic. Always carries file, line and column, and a Chinese message
    /// (spec v0.30, section 9.3). Candidate lists are appended to the message by the producer.
    /// </summary>
    public sealed class Diagnostic
    {
        public readonly string Path;
        public readonly int Line;
        public readonly int Column;
        public readonly DiagnosticSeverity Severity;
        public readonly string Message;

        public Diagnostic(string path, int line, int column, DiagnosticSeverity severity, string message)
        {
            Path = path;
            Line = line;
            Column = column;
            Severity = severity;
            Message = message ?? string.Empty;
        }

        public static Diagnostic Error(string path, int line, int column, string message)
        {
            return new Diagnostic(path, line, column, DiagnosticSeverity.Error, message);
        }

        public static Diagnostic Warning(string path, int line, int column, string message)
        {
            return new Diagnostic(path, line, column, DiagnosticSeverity.Warning, message);
        }

        public override string ToString()
        {
            return (Path ?? "<script>") + "(" + Line + "," + Column + "): " +
                   (Severity == DiagnosticSeverity.Error ? "错误" : "警告") + "：" + Message;
        }
    }

    public sealed class DiagnosticBag
    {
        private readonly List<Diagnostic> _items = new List<Diagnostic>();

        public IReadOnlyList<Diagnostic> Items
        {
            get { return _items; }
        }

        public int Count
        {
            get { return _items.Count; }
        }

        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (_items[i].Severity == DiagnosticSeverity.Error) return true;
                }
                return false;
            }
        }

        public void Add(Diagnostic diagnostic)
        {
            if (diagnostic != null) _items.Add(diagnostic);
        }

        public void AddRange(IEnumerable<Diagnostic> diagnostics)
        {
            if (diagnostics == null) return;
            foreach (Diagnostic d in diagnostics) Add(d);
        }

        public void Clear()
        {
            _items.Clear();
        }

        public int IndexOf(Diagnostic diagnostic)
        {
            return _items.IndexOf(diagnostic);
        }

        public void Truncate(int count)
        {
            while (_items.Count > count) _items.RemoveAt(_items.Count - 1);
        }

        public string[] Messages()
        {
            var result = new string[_items.Count];
            for (int i = 0; i < _items.Count; i++) result[i] = _items[i].Message;
            return result;
        }

        public string Describe()
        {
            if (_items.Count == 0) return "无诊断";
            var parts = new string[_items.Count];
            for (int i = 0; i < _items.Count; i++) parts[i] = _items[i].ToString();
            return string.Join(Environment.NewLine, parts);
        }
    }

    /// <summary>Formatting helpers shared by every diagnostic that has to list candidates.</summary>
    public static class Candidates
    {
        public static string Join(IEnumerable<string> items)
        {
            if (items == null) return string.Empty;
            var list = new List<string>();
            foreach (string item in items)
            {
                if (!string.IsNullOrEmpty(item)) list.Add(item);
            }
            return string.Join(" / ", list.ToArray());
        }

        public static string List(string label, IEnumerable<string> items)
        {
            return label + "：" + Join(items);
        }
    }
}
