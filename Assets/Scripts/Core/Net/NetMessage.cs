using System;
using System.Collections.Generic;
using System.Text;

namespace ChainKnights.Core.Net
{
    /// <summary>
    /// 선 위를 오가는 메시지 한 통: 종류 + 문자열 칸들. 탭으로 나누고 탭·줄바꿈·역슬래시만 이스케이프한다.
    /// 라이브러리 없이 Core 안에서 끝나므로 서버(호스트)와 클라이언트가 같은 코드를 쓴다.
    /// </summary>
    public sealed class NetMessage
    {
        public string Type { get; }
        public IReadOnlyList<string> Fields { get; }

        public NetMessage(string type, params string[] fields)
        {
            Type = type ?? "";
            Fields = fields ?? Array.Empty<string>();
        }

        public NetMessage(string type, IReadOnlyList<string> fields)
        {
            Type = type ?? "";
            Fields = fields ?? Array.Empty<string>();
        }

        /// <summary>없는 칸은 빈 문자열.</summary>
        public string this[int index] => index >= 0 && index < Fields.Count ? Fields[index] ?? "" : "";

        public int Int(int index, int fallback = 0) => int.TryParse(this[index], out int value) ? value : fallback;

        public bool Bool(int index) => this[index] == "1";

        public string Encode()
        {
            var sb = new StringBuilder();
            Escape(sb, Type);
            foreach (var field in Fields)
            {
                sb.Append('\t');
                Escape(sb, field ?? "");
            }
            return sb.ToString();
        }

        public static NetMessage Decode(string line)
        {
            if (line == null)
                return new NetMessage("");
            var parts = new List<string>();
            var sb = new StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\t')
                {
                    parts.Add(sb.ToString());
                    sb.Clear();
                }
                else if (c == '\\' && i + 1 < line.Length)
                {
                    char next = line[++i];
                    sb.Append(next == 't' ? '\t' : next == 'n' ? '\n' : next == 'r' ? '\r' : next);
                }
                else
                    sb.Append(c);
            }
            parts.Add(sb.ToString());
            string type = parts[0];
            parts.RemoveAt(0);
            return new NetMessage(type, parts);
        }

        private static void Escape(StringBuilder sb, string text)
        {
            foreach (char c in text)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    default: sb.Append(c); break;
                }
            }
        }

        public override string ToString() => Encode().Replace('\t', ' ');
    }
}
