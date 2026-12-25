using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Enums;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Regression.Tests;

/// <summary>A pair the core reported; the transform turns First into Second.</summary>
public sealed record Found(string First, string Second, double Difference, CoreDll.TransformType Transform)
{
    /// <summary>The same pair with the file asked for as the first one.</summary>
    public Found From(string file) => First.Equals(file, StringComparison.OrdinalIgnoreCase) ? this :
        new Found(Second, First, Difference, Transform switch
        {
            CoreDll.TransformType.Turn_90 => CoreDll.TransformType.Turn_270,
            CoreDll.TransformType.Turn_270 => CoreDll.TransformType.Turn_90,
            _ => Transform, // the others undo themselves
        });

    // The core gives files with the same bytes 0, and adds 1e-6 to the
    // difference of other files with the same pixels; the program shows
    // both as 0.00.
    public bool IsIdentical => Difference < 0.00001;

    public string DifferenceText => IsIdentical ? "0.00 (identical)" : Difference.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>Searches of a case's folder by AntiDupl.dll.</summary>
public static class SearchRun
{
    /// <summary>The algorithms every case is searched with, and their thresholds: the program's defaults.</summary>
    public static readonly IReadOnlyDictionary<string, double> Thresholds = new Dictionary<string, double>
    {
        [nameof(AlgorithmComparing.SquaredSum)] = 5,
        [nameof(AlgorithmComparing.SSIM)] = 20,
        [nameof(AlgorithmComparing.LocalColor)] = 4,
        [nameof(AlgorithmComparing.Butteraugli)] = 12,
        [nameof(AlgorithmComparing.ButteraugliAligned)] = 12,
    };

    /// <summary>The core's user folder: its logs, the image database, Butteraugli's scores.</summary>
    private static readonly string User = Path.Combine(AppContext.BaseDirectory, "user");

    static SearchRun()
    {
        // CoreLib asks Windows for "AntiDupl.dll" by its name alone and gets
        // the one loaded here: the build's, in the folder over this one.
        string tests = AppContext.BaseDirectory.TrimEnd('\\');
        NativeLibrary.Load(Path.Combine(Path.GetDirectoryName(tests)!, "AntiDupl.dll"));
    }

    /// <summary>
    /// Searches twice, the second time with the image database the first
    /// one saved, as the program does: both have to find the same.
    /// </summary>
    public static List<Found> Run(TestCase testCase, string algorithm)
    {
        // Nothing of an earlier search may help this one. The core's logs
        // stay, which it keeps open until the process ends.
        if (Directory.Exists(User))
        {
            foreach (string folder in Directory.EnumerateDirectories(User))
                Directory.Delete(folder, true);
            foreach (string file in Directory.EnumerateFiles(User).Where(f => Path.GetExtension(f) != ".txt"))
                File.Delete(file);
        }
        string images = Path.Combine(User, "images");
        Directory.CreateDirectory(images);

        List<Found> first = Search(testCase, algorithm, images), second = Search(testCase, algorithm, images);
        if (!first.SequenceEqual(second))
            throw new InvalidOperationException("The search with the saved image database found other results.\n" +
                $"First:\n{Describe(first, algorithm)}\nWith the database:\n{Describe(second, algorithm)}");
        return first;
    }

    public static string Describe(IEnumerable<Found> found, string algorithm)
    {
        var lines = found.Select(f => $"  {f.First} | {f.Second} : {algorithm} {f.DifferenceText}" +
            (f.Transform == CoreDll.TransformType.Turn_0 ? "" : $", {f.Transform}")).ToList();
        return lines.Count > 0 ? string.Join('\n', lines) : "  nothing";
    }

    private static List<Found> Search(TestCase testCase, string algorithm, string images)
    {
        using var core = new CoreLib(User);
        core.SetDefaultOptions();
        core.searchPath = new[] { new CorePathWithSubFolder { path = testCase.Folder, enableSubFolder = false } };

        // What decides here is the algorithm, not the filters before it.
        CoreCompareOptions compare = core.compareOptions;
        compare.algorithmComparing = Enum.Parse<AlgorithmComparing>(algorithm);
        compare.thresholdDifference = Thresholds[algorithm];
        compare.sizeControl = compare.typeControl = compare.ratioControl = false;
        compare.minimalImageSize = 0;
        compare.maximalImageSize = 99999;
        core.compareOptions = compare;
        CoreDefectOptions defect = core.defectOptions;
        defect.checkOnDefect = true;
        defect.checkOnBlockiness = defect.checkOnBlurring = false;
        core.defectOptions = defect;
        foreach ((string name, string value) in testCase.Options)
            SetOption(core, name, value);

        if (Directory.EnumerateFileSystemEntries(images).Any())
            core.Load(CoreDll.FileType.ImageDataBase, images, false);
        if (!core.Search())
            throw new InvalidOperationException("The search failed.");
        core.Save(CoreDll.FileType.ImageDataBase, images);

        // An image that is passed over would look like one without copies.
        uint searched = core.GetStatistic().collectedImageNumber;
        if (searched != testCase.Images.Length)
            throw new InvalidOperationException($"{searched} images were searched, not the {testCase.Images.Length} of the folder: {string.Join(", ", testCase.Images)}");
        CoreResult[] results = core.GetResultSize() > 0 ? core.GetResult(0, core.GetResultSize()) : Array.Empty<CoreResult>();
        foreach (CoreResult result in results.Where(r => r.type == CoreDll.ResultType.DefectImage))
            throw new InvalidOperationException($"{Path.GetFileName(result.first.path)} could not be read ({result.defect}).");
        // Which file of a pair is the first one is up to the core's threads.
        return results.Select(r => new Found(Path.GetFileName(r.first.path), Path.GetFileName(r.second.path), r.difference, r.transform))
            .Select(f => string.CompareOrdinal(f.First, f.Second) <= 0 ? f : f.From(f.Second))
            .OrderBy(f => f.First, StringComparer.Ordinal).ThenBy(f => f.Second, StringComparer.Ordinal).ToList();
    }

    /// <summary>Sets any option of the core by the name of its field, so that a new one needs nothing here.</summary>
    private static void SetOption(CoreLib core, string name, string value)
    {
        var names = new List<string>();
        foreach (PropertyInfo group in typeof(CoreLib).GetProperties().Where(p => p.Name.EndsWith("Options")))
        {
            object options = group.GetValue(core)!;
            FieldInfo[] fields = options.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
            FieldInfo? field = fields.FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (field == null)
            {
                names.AddRange(fields.Select(f => f.Name));
                continue;
            }
            field.SetValue(options, field.FieldType.IsEnum ? Enum.Parse(field.FieldType, value, true) :
                Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
            group.SetValue(core, options);
            return;
        }
        throw new FormatException($"There is no option '{name}'. The options: {string.Join(", ", names)}");
    }
}
