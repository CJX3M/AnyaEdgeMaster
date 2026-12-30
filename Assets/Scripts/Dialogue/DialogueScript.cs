using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

public class DialogueOption
{
    public string text, label;
}

public class DialogueNode
{
    public enum Kind { Say, Narrate, Choice, Jump, Event, If, End }

    public Kind kind;
    public string speaker, mood, pos, text, label, cmd, flag;
    public bool negate;
    public string[] args = new string[0];
    public List<DialogueOption> options;
    public int sourceLine;
}

// Parses the plain-text dialogue format (see Assets/Resources/Dialogue/README.txt):
//   Anya [surprised] @left: Hello!      speaker, optional mood and screen position
//   * The wind howls.                   narration (no portrait)
//   ? What do you say?                  choice block, followed by "- option -> label" lines
//   :label   /   -> label               jump target / jump
//   @give gold 50    @flag met_orin     events;   @if flag -> label   conditional jump;   @end
public class DialogueScript
{
    public readonly List<DialogueNode> nodes = new List<DialogueNode>();
    public readonly Dictionary<string, int> labels = new Dictionary<string, int>();

    static readonly Regex SayRx = new Regex(
        @"^(?<name>[^\[\]:@\-\*\?][^\[\]:@]*?)\s*(?:\[(?<mood>[\w\-]+)\])?\s*(?:@(?<pos>left|center|right))?\s*:\s*(?<text>.*)$",
        RegexOptions.IgnoreCase);

    public static DialogueScript Parse(string source)
    {
        var script = new DialogueScript();
        var lines = source.Replace("\r", "").Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;

            if (line[0] == ':')
            {
                script.labels[line.Substring(1).Trim()] = script.nodes.Count;
            }
            else if (line.StartsWith("->"))
            {
                script.nodes.Add(new DialogueNode { kind = DialogueNode.Kind.Jump, label = line.Substring(2).Trim(), sourceLine = i + 1 });
            }
            else if (line[0] == '@')
            {
                script.ParseEvent(line, i + 1);
            }
            else if (line[0] == '*')
            {
                script.nodes.Add(new DialogueNode { kind = DialogueNode.Kind.Narrate, text = Unescape(line.Substring(1).Trim()), sourceLine = i + 1 });
            }
            else if (line[0] == '?')
            {
                var node = new DialogueNode
                {
                    kind = DialogueNode.Kind.Choice, text = Unescape(line.Substring(1).Trim()),
                    options = new List<DialogueOption>(), sourceLine = i + 1
                };
                int j = i + 1;
                for (; j < lines.Length; j++)
                {
                    string l = lines[j].Trim();
                    if (l.Length == 0 || l.StartsWith("#")) continue;
                    if (!l.StartsWith("-") || l.StartsWith("->")) break;
                    string body = l.Substring(1).Trim();
                    int arrow = body.LastIndexOf("->");
                    node.options.Add(new DialogueOption
                    {
                        text = Unescape(arrow >= 0 ? body.Substring(0, arrow).Trim() : body),
                        label = arrow >= 0 ? body.Substring(arrow + 2).Trim() : null
                    });
                }
                i = j - 1;
                script.nodes.Add(node);
            }
            else
            {
                var m = SayRx.Match(line);
                if (!m.Success)
                {
                    Debug.LogWarning("Dialogue: cannot parse line " + (i + 1) + ": " + line);
                    continue;
                }
                script.nodes.Add(new DialogueNode
                {
                    kind = DialogueNode.Kind.Say,
                    speaker = m.Groups["name"].Value.Trim(),
                    mood = m.Groups["mood"].Success ? m.Groups["mood"].Value.ToLower() : null,
                    pos = m.Groups["pos"].Success ? m.Groups["pos"].Value.ToLower() : null,
                    text = Unescape(m.Groups["text"].Value.Trim()),
                    sourceLine = i + 1
                });
            }
        }
        return script;
    }

    void ParseEvent(string line, int sourceLine)
    {
        var parts = line.Substring(1).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;
        string cmd = parts[0].ToLower();

        if (cmd == "end") { nodes.Add(new DialogueNode { kind = DialogueNode.Kind.End, sourceLine = sourceLine }); return; }

        if (cmd == "if" || cmd == "ifnot")
        {
            int arrow = line.IndexOf("->");
            if (parts.Length < 2 || arrow < 0) { Debug.LogWarning("Dialogue: bad @" + cmd + " on line " + sourceLine); return; }
            nodes.Add(new DialogueNode
            {
                kind = DialogueNode.Kind.If, flag = parts[1], negate = cmd == "ifnot",
                label = line.Substring(arrow + 2).Trim(), sourceLine = sourceLine
            });
            return;
        }

        var args = new string[parts.Length - 1];
        System.Array.Copy(parts, 1, args, 0, args.Length);
        nodes.Add(new DialogueNode { kind = DialogueNode.Kind.Event, cmd = cmd, args = args, sourceLine = sourceLine });
    }

    static string Unescape(string s) => s.Replace("\\n", "\n");
}
