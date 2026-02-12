using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace KspMissionControl
{
    public static class JsonSerializer
    {
        public static string Serialize(object obj)
        {
            var sb = new StringBuilder();
            WriteValue(sb, obj);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object obj)
        {
            if (obj == null)
            {
                sb.Append("null");
            }
            else if (obj is string)
            {
                WriteString(sb, (string)obj);
            }
            else if (obj is bool)
            {
                sb.Append((bool)obj ? "true" : "false");
            }
            else if (obj is double)
            {
                double d = (double)obj;
                sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("G", CultureInfo.InvariantCulture));
            }
            else if (obj is float)
            {
                float f = (float)obj;
                sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "null" : f.ToString("G", CultureInfo.InvariantCulture));
            }
            else if (obj is int)
            {
                sb.Append(((int)obj).ToString(CultureInfo.InvariantCulture));
            }
            else if (obj is IDictionary<string, object>)
            {
                WriteDict(sb, (IDictionary<string, object>)obj);
            }
            else if (obj is IList)
            {
                WriteList(sb, (IList)obj);
            }
            else
            {
                // Fallback: treat as string
                WriteString(sb, obj.ToString());
            }
        }

        private static void WriteDict(StringBuilder sb, IDictionary<string, object> dict)
        {
            sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, object> kvp in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteString(sb, kvp.Key);
                sb.Append(':');
                WriteValue(sb, kvp.Value);
            }
            sb.Append('}');
        }

        private static void WriteList(StringBuilder sb, IList list)
        {
            sb.Append('[');
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                WriteValue(sb, list[i]);
            }
            sb.Append(']');
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ')
                            sb.AppendFormat("\\u{0:X4}", (int)c);
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
