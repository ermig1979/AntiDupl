using System.Globalization;
using System.Reflection;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Regression.Tests;

/// <summary>One folder of Cases: its images, and what case.txt says about them (see README.md).</summary>
public sealed class TestCase
{
    public const string FileName = "case.txt";

    public static readonly string Root = typeof(TestCase).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "CasesFolder").Value!;

    /// <summary>A line about files: each pair of them has to be as it says.</summary>
    public sealed record Rule(string Line, string[] Files, Expectation[] Expectations);

    public string Folder { get; }
    public string[] Images { get; }
    public string? KnownIssue { get; private set; }
    public List<(string Name, string Value)> Options { get; } = new();
    public List<Rule> Rules { get; } = new();

    public TestCase(string name)
    {
        Folder = Path.Combine(Root, name);
        Images = Directory.EnumerateFiles(Folder).Select(f => Path.GetFileName(f)!).Where(f => f != FileName).ToArray();
        string file = Path.Combine(Folder, FileName);
        if (!File.Exists(file))
            return;
        foreach (string text in File.ReadLines(file))
        {
            string line = text.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            try
            {
                Read(line);
            }
            catch (FormatException e)
            {
                throw new FormatException($"{name}\\{FileName}: '{line}'\n  {e.Message}");
            }
        }
    }

    public static IEnumerable<string> Names() =>
        Directory.EnumerateDirectories(Root).Select(d => Path.GetFileName(d)!).OrderBy(n => n, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether nothing is said about the images yet.</summary>
    public static bool IsNew(string name)
    {
        try
        {
            return new TestCase(name).Rules.Count == 0;
        }
        catch (FormatException)
        {
            return false; // for the test itself to tell
        }
    }

    private void Read(string line)
    {
        const string knownIssue = "known issue:", option = "option ";
        if (line.StartsWith(knownIssue, StringComparison.OrdinalIgnoreCase))
        {
            KnownIssue = line[knownIssue.Length..].Trim();
            return;
        }
        if (line.StartsWith(option, StringComparison.OrdinalIgnoreCase))
        {
            string[] parts = line[option.Length..].Split('=', StringSplitOptions.TrimEntries);
            if (parts.Length != 2)
                throw new FormatException("An option is written: option <name> = <value>");
            Options.Add((parts[0], parts[1]));
            return;
        }
        int colon = line.LastIndexOf(':');
        string[] files = (colon < 0 ? line : line[..colon]).Split('|', StringSplitOptions.TrimEntries);
        if (colon < 0 || files.Length < 2)
            throw new FormatException("A pair is written: <file> | <file> : <what is expected>");
        foreach (string file in files)
            if (!File.Exists(Path.Combine(Folder, file)))
                throw new FormatException($"There is no file '{file}' in the folder.");
        Rules.Add(new Rule(line, files, line[(colon + 1)..].Split(',', StringSplitOptions.TrimEntries).Select(Expectation.Parse).ToArray()));
    }
}

/// <summary>
/// One of the expectations of a line: "no", "identical", "SSIM 4", "SSIM 2-6",
/// "SSIM no", "Turn_90". Without an algorithm's name it is for all of them.
/// </summary>
public sealed class Expectation
{
    private string? m_algorithm;
    private Func<Found?, bool> m_holds = _ => true;

    public bool IsFor(string algorithm) => m_algorithm == null || m_algorithm == algorithm;

    public bool Holds(Found? found) => m_holds(found);

    public static Expectation Parse(string text)
    {
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var expectation = new Expectation();
        if (words.Length > 1 && SearchRun.Thresholds.Keys.FirstOrDefault(a => a.Equals(words[0], StringComparison.OrdinalIgnoreCase)) is string algorithm)
        {
            expectation.m_algorithm = algorithm;
            words = words[1..];
        }
        string what = string.Join(' ', words);
        string[] range = what.Split('-');
        if (what == "no")
            expectation.m_holds = found => found == null;
        else if (what == "identical")
            expectation.m_holds = found => found != null && found.IsIdentical;
        else if (what == "not identical")
            expectation.m_holds = found => found == null || !found.IsIdentical;
        else if (what.Length > 0 && !char.IsDigit(what[0]) && Enum.TryParse(what, true, out CoreDll.TransformType transform))
            expectation.m_holds = found => found != null && found.Transform == transform;
        else if (expectation.m_algorithm != null && range.Length <= 2 && range.All(r => IsNumber(r, out _)))
        {
            IsNumber(range[^1], out double max);
            double min = 0;
            if (range.Length == 2)
                IsNumber(range[0], out min);
            expectation.m_holds = found => found != null && found.Difference >= min && found.Difference <= max;
        }
        else
            throw new FormatException($"'{text}' is none of: no, identical, not identical, <algorithm> 4, <algorithm> 2-6, <algorithm> no, " +
                $"{string.Join(", ", Enum.GetNames<CoreDll.TransformType>())}\n  Algorithms: {string.Join(", ", SearchRun.Thresholds.Keys)}");
        return expectation;
    }

    private static bool IsNumber(string text, out double value) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
}
