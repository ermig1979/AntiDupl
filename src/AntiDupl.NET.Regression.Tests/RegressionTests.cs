using System.Globalization;
using Xunit;
using Xunit.Abstractions;

namespace AntiDupl.NET.Regression.Tests;

/// <summary>Every folder of Cases, searched with every algorithm.</summary>
public sealed class RegressionTests
{
    private readonly ITestOutputHelper m_output;

    public RegressionTests(ITestOutputHelper output)
    {
        m_output = output;
    }

    private const string NewCase = "new";

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (string name in TestCase.Names())
            foreach (string algorithm in TestCase.IsNew(name) ? new[] { NewCase } : SearchRun.Thresholds.Keys)
                data.Add(name, algorithm);
        return data;
    }

    [SkippableTheory]
    [MemberData(nameof(Cases))]
    public void Case(string name, string algorithm)
    {
        var testCase = new TestCase(name);
        if (algorithm == NewCase)
            Assert.Fail($"{name}\\{TestCase.FileName} says nothing about its images yet. " +
                $"If all of this is right, copy it there:\n\n{Suggest(testCase)}");

        List<string> problems = Check(testCase, algorithm);
        if (testCase.KnownIssue != null)
            throw new SkippedException(problems.Count > 0 ? $"Known issue: {testCase.KnownIssue}" :
                $"Works now: the line 'known issue: {testCase.KnownIssue}' can go once this is so for every algorithm.");
        if (problems.Count > 0)
            Assert.Fail(string.Join('\n', problems));
    }

    private List<string> Check(TestCase testCase, string algorithm)
    {
        List<Found> found;
        try
        {
            found = SearchRun.Run(testCase, algorithm);
        }
        catch (InvalidOperationException e)
        {
            return new List<string> { e.Message };
        }
        m_output.WriteLine($"Found with {algorithm}, threshold {SearchRun.Thresholds[algorithm]}:\n{SearchRun.Describe(found, algorithm)}");

        var problems = new List<string>();
        var unlisted = new List<Found>(found);
        foreach (TestCase.Rule rule in testCase.Rules)
            for (int i = 0; i < rule.Files.Length; ++i)
                for (int j = i + 1; j < rule.Files.Length; ++j)
                {
                    Found? pair = found.FirstOrDefault(f => IsPair(f, rule.Files[i], rule.Files[j]));
                    if (pair != null)
                        unlisted.Remove(pair);
                    if (rule.Expectations.Where(e => e.IsFor(algorithm)).Any(e => !e.Holds(pair?.From(rule.Files[i]))))
                        problems.Add($"{rule.Files[i]} | {rule.Files[j]}: " +
                            (pair == null ? "not found" : $"found with {pair.DifferenceText}, {pair.From(rule.Files[i]).Transform}") +
                            $"\n  expected: {rule.Line}");
                }
        problems.AddRange(unlisted.Select(f => $"{f.First} | {f.Second}: found with {f.DifferenceText}, and {TestCase.FileName} has no line for them"));
        return problems;
    }

    private static bool IsPair(Found found, string a, string b) =>
        found.First.Equals(a, StringComparison.OrdinalIgnoreCase) && found.Second.Equals(b, StringComparison.OrdinalIgnoreCase) ||
        found.First.Equals(b, StringComparison.OrdinalIgnoreCase) && found.Second.Equals(a, StringComparison.OrdinalIgnoreCase);

    /// <summary>What every algorithm finds, as lines for case.txt: each difference with a quarter of room either way.</summary>
    private static string Suggest(TestCase testCase)
    {
        var lines = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (string algorithm in SearchRun.Thresholds.Keys)
            foreach (Found f in SearchRun.Run(testCase, algorithm))
            {
                string files = $"{f.First} | {f.Second}";
                if (!lines.TryGetValue(files, out List<string>? expectations))
                    lines[files] = expectations = new List<string>();
                if (f.Transform != Core.Original.CoreDll.TransformType.Turn_0 && !expectations.Contains(f.Transform.ToString()))
                    expectations.Insert(0, f.Transform.ToString());
                double min = Math.Floor(f.Difference * 75) / 100, max = Math.Ceiling(f.Difference * 125 + 1) / 100;
                expectations.Add(algorithm + " " + (f.IsIdentical ? "identical" :
                    (min > 0 ? min.ToString(CultureInfo.InvariantCulture) + "-" : "") + max.ToString(CultureInfo.InvariantCulture)));
            }
        foreach (List<string> expectations in lines.Values)
            if (expectations.Count(e => e.EndsWith("identical")) == SearchRun.Thresholds.Count)
            {
                expectations.RemoveAll(e => e.EndsWith("identical"));
                expectations.Insert(0, "identical");
            }
        return lines.Count > 0 ? string.Join('\n', lines.Select(l => $"{l.Key} : {string.Join(", ", l.Value)}")) :
            "(No pair was found. Write the pairs that must not be found, as: <file> | <file> : no)";
    }
}
