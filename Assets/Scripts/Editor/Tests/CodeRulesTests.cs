using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Keeps game code free of hidden connections (Docs/adr/0001-inspector-wiring-no-scene-lookups.md):
/// no scene searches, singletons, GameSession.Current, child/parent component searches for wiring,
/// name lookups or tags. Editor folders are exempt. A line may break a rule only with a
/// "// rule-exception: reason" comment; every exception is printed so it stays visible.
/// </summary>
public class CodeRulesTests
{
    public const string ExceptionMarker = "// rule-exception:";

    private static readonly (string rule, Regex pattern)[] Banned =
    {
        ("scene search", new Regex(@"\bFind(Any|First)?Objects?(Of|By)Type\b")),
        ("scene search", new Regex(@"\bGameObject\.Find\w*\s*\(")),
        ("scene search", new Regex(@"\bFind(GameObjects?)?WithTag\b")),
        ("scene search", new Regex(@"\bResources\.FindObjectsOfTypeAll\b")),
        ("scene search", new Regex(@"\bCamera\.main\b")),
        ("name lookup", new Regex(@"\.Find\s*\(\s*""")),
        ("singleton", new Regex(@"\bstatic\s+[\w<>\.]+\s+Instance\b")),
        ("singleton", new Regex(@"(?<!BindingFlags)\.Instance\b")),
        ("global session", new Regex(@"\bGameSession\.Current\b")),
        ("child/parent search", new Regex(@"\bGetComponents?In(Children|Parent)\b")),
        ("tag check", new Regex(@"\bCompareTag\s*\(")),
        ("tag check", new Regex(@"\.tag\s*[!=]=")),
    };

    /// <summary>Folders of game code, relative to Assets. Anything under an Editor folder is skipped.</summary>
    private static readonly string[] GameCodeFolders = { "Scripts", "ScriptableObjects" };

    public struct Finding
    {
        public string file;
        public int line;
        public string rule;
        public string code;
        public bool isException;

        public override string ToString() => $"{file}:{line}  [{rule}]  {code.Trim()}";
    }

    /// <summary>Rule findings in one file's text (comments and commented-out code are ignored).</summary>
    public static List<Finding> Scan(string text, string fileName)
    {
        var findings = new List<Finding>();
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        bool inBlockComment = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i];
            string code = StripComments(raw, ref inBlockComment);
            if (code.Trim().Length == 0)
                continue;
            foreach (var (rule, pattern) in Banned)
            {
                if (!pattern.IsMatch(code))
                    continue;
                findings.Add(new Finding
                {
                    file = fileName,
                    line = i + 1,
                    rule = rule,
                    code = raw,
                    isException = raw.Contains(ExceptionMarker),
                });
                break; // one finding per line is enough
            }
        }
        return findings;
    }

    /// <summary>The code part of a line: drops // comments and /* */ blocks (string contents are kept).</summary>
    private static string StripComments(string line, ref bool inBlockComment)
    {
        var code = new StringBuilder();
        bool inString = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            char next = i + 1 < line.Length ? line[i + 1] : '\0';
            if (inBlockComment)
            {
                if (c == '*' && next == '/')
                {
                    inBlockComment = false;
                    i++;
                }
                continue;
            }
            if (inString)
            {
                code.Append(c);
                if (c == '\\')
                {
                    if (i + 1 < line.Length)
                        code.Append(line[++i]);
                }
                else if (c == '"')
                    inString = false;
                continue;
            }
            if (c == '"')
            {
                inString = true;
                code.Append(c);
                continue;
            }
            if (c == '/' && next == '/')
                break;
            if (c == '/' && next == '*')
            {
                inBlockComment = true;
                i++;
                continue;
            }
            code.Append(c);
        }
        return code.ToString();
    }

    private static IEnumerable<string> GameCodeFiles()
    {
        foreach (string folder in GameCodeFolders)
        {
            string root = Path.Combine(Application.dataPath, folder);
            if (!Directory.Exists(root))
                continue;
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string relative = "Assets/" + folder + "/" + file.Substring(root.Length + 1).Replace('\\', '/');
                if (relative.Split('/').Contains("Editor"))
                    continue;
                yield return file;
            }
        }
    }

    [Test]
    public void GameCode_HasNoHiddenLookups()
    {
        var violations = new List<Finding>();
        var exceptions = new List<Finding>();
        foreach (string file in GameCodeFiles())
        {
            string relative = "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/');
            foreach (Finding f in Scan(File.ReadAllText(file), relative))
                (f.isException ? exceptions : violations).Add(f);
        }

        if (exceptions.Count > 0)
            TestContext.WriteLine($"Rule exceptions ({exceptions.Count}):\n" + string.Join("\n", exceptions));
        Assert.IsEmpty(violations,
            "Game code must get its references from the Inspector or its spawner (Docs/adr/0001). Fix these, " +
            $"or add '{ExceptionMarker} <reason>' to a line that truly can't:\n" + string.Join("\n", violations));
    }

    [Test]
    public void Scan_CatchesBannedCalls_ButNotCommentsOrExceptions()
    {
        string sample = string.Join("\n",
            "var a = FindAnyObjectByType<Ship>();",
            "AI_Manager.Instance.TriggerMessage(\"x\");",
            "laser = GetComponentInChildren<LaserController>();",
            "if (other.CompareTag(\"Player\")) { }",
            "var t = transform.Find(\"Child\");",
            "// FindAnyObjectByType<Ship>(); in a comment",
            "/* GameSession.Current",
            "   still in the block */",
            "var f = type.GetFields(BindingFlags.Public | BindingFlags.Instance);",
            "var b = FindObjectsByType<Ship>(); " + ExceptionMarker + " test");

        List<Finding> found = Scan(sample, "sample.cs");
        Assert.AreEqual(new[] { 1, 2, 3, 4, 5, 10 }, found.Select(f => f.line).ToArray());
        Assert.IsTrue(found.Single(f => f.line == 10).isException);
    }
}
