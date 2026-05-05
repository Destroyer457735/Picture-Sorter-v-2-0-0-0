using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace DebugLogger
{
    public static class Log
    {
        public struct LogFile
        {
            private List<string> content;
            public bool writeToDebug;
            public LogFile(List<string> _content, bool _writeToDebug)
            {
                content = _content;
                writeToDebug = _writeToDebug;
            }
            public void WriteLine(string s)
            {
                if (content == null)
                    content = new List<string>();
                content.Add(s);
                if (writeToDebug)
                {
                    Debug.WriteLine(s);
                }
            }
            public void WriteBulk(string[] sa)
            {
                if (content == null)
                    content = new List<string>();
                foreach(string s in sa)
                {
                    content.Add(s);
                    if (writeToDebug)
                    {
                        Debug.WriteLine(s);
                    }
                }
            }
            public void WriteToDisk(string path)
            {
                Debug.WriteLine($"{String.Join("\n", content)}");
                if (content == null)
                    return;
                if(!Directory.Exists(System.IO.Path.GetDirectoryName(path)))
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllText(path, String.Join("\n", content));
            }
            public void GetContents(out string contents)
            {
                contents = String.Join("\n", content);
            }
            public void ClearLog()
            {
                content = null;
            }
        }
    }
}
