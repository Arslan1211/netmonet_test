using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NetmonetInstaller.Models
{
    public class IniSectionEntry
    {
        public string Key;
        public string Value;

        public IniSectionEntry(string key, string value)
        {
            Key = key;
            Value = value;
        }
    }

    public class IniFile
    {
        private readonly Dictionary<string, List<IniSectionEntry>> _sections =
            new Dictionary<string, List<IniSectionEntry>>(StringComparer.OrdinalIgnoreCase);

        private readonly List<string> _sectionOrder = new List<string>();

        public static IniFile Parse(string content)
        {
            IniFile ini = new IniFile();
            if (content == null) return ini;

            string currentSection = "";
            using (StringReader reader = new StringReader(content))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith(";"))
                        continue;

                    if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                    {
                        currentSection = trimmed.Substring(1, trimmed.Length - 2).Trim();
                        ini.EnsureSection(currentSection);
                        continue;
                    }

                    int eqIndex = trimmed.IndexOf('=');
                    if (eqIndex <= 0) continue;

                    string key = trimmed.Substring(0, eqIndex).Trim();
                    string val = trimmed.Substring(eqIndex + 1).Trim();
                    val = Unquote(val);

                    ini.SetValue(currentSection, key, val);
                }
            }

            return ini;
        }

        public static IniFile LoadFromFile(string path)
        {
            string content = File.ReadAllText(path, Encoding.UTF8);
            return Parse(content);
        }

        private static string Unquote(string value)
        {
            if (value.Length >= 2)
            {
                if ((value[0] == '\'' && value[value.Length - 1] == '\'') ||
                    (value[0] == '"' && value[value.Length - 1] == '"'))
                {
                    return value.Substring(1, value.Length - 2);
                }
            }
            return value;
        }

        private void EnsureSection(string section)
        {
            if (!_sections.ContainsKey(section))
            {
                _sections[section] = new List<IniSectionEntry>();
                _sectionOrder.Add(section);
            }
        }

        public bool HasSection(string section)
        {
            return _sections.ContainsKey(section);
        }

        public List<IniSectionEntry> GetSectionEntries(string section)
        {
            List<IniSectionEntry> entries;
            if (_sections.TryGetValue(section, out entries))
            {
                return new List<IniSectionEntry>(entries);
            }
            return new List<IniSectionEntry>();
        }

        public string GetValue(string section, string key, string defaultValue)
        {
            List<IniSectionEntry> entries;
            if (_sections.TryGetValue(section, out entries))
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (string.Equals(entries[i].Key, key, StringComparison.OrdinalIgnoreCase))
                    {
                        return entries[i].Value;
                    }
                }
            }
            return defaultValue;
        }

        public int GetInt(string section, string key, int defaultValue)
        {
            string raw = GetValue(section, key, null);
            int parsed;
            if (!string.IsNullOrEmpty(raw) && int.TryParse(raw.Trim(), out parsed))
                return parsed;
            return defaultValue;
        }

        public bool GetBool(string section, string key, bool defaultValue)
        {
            string raw = GetValue(section, key, null);
            if (string.IsNullOrEmpty(raw)) return defaultValue;
            string t = raw.Trim().ToLowerInvariant();
            if (t == "true" || t == "1" || t == "yes") return true;
            if (t == "false" || t == "0" || t == "no") return false;
            return defaultValue;
        }

        public void SetValue(string section, string key, string value)
        {
            EnsureSection(section);
            List<IniSectionEntry> entries = _sections[section];
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    entries[i].Value = value;
                    return;
                }
            }
            entries.Add(new IniSectionEntry(key, value));
        }

        public static bool UpdateKeyInRawFile(string filePath, string section, string key, string newValue)
        {
            if (!File.Exists(filePath)) return false;

            string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
            List<string> output = new List<string>(lines.Length + 2);
            string currentSection = "";
            bool sectionFound = false;
            bool keyUpdated = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();

                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    if (sectionFound && !keyUpdated)
                    {
                        output.Add(key + " = " + newValue);
                        keyUpdated = true;
                    }

                    currentSection = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    sectionFound = string.Equals(currentSection, section, StringComparison.OrdinalIgnoreCase);
                    output.Add(line);
                    continue;
                }

                if (sectionFound && !keyUpdated && !trimmed.StartsWith("#") && !trimmed.StartsWith(";"))
                {
                    int eqIndex = trimmed.IndexOf('=');
                    if (eqIndex > 0)
                    {
                        string existingKey = trimmed.Substring(0, eqIndex).Trim();
                        if (string.Equals(existingKey, key, StringComparison.OrdinalIgnoreCase))
                        {
                            output.Add(key + " = " + newValue);
                            keyUpdated = true;
                            continue;
                        }
                    }
                }

                output.Add(line);
            }

            if (sectionFound && !keyUpdated)
            {
                output.Add(key + " = " + newValue);
                keyUpdated = true;
            }
            else if (!sectionFound)
            {
                output.Add("");
                output.Add("[" + section + "]");
                output.Add(key + " = " + newValue);
            }

            File.WriteAllLines(filePath, output.ToArray(), new UTF8Encoding(false));
            return true;
        }
    }
}
