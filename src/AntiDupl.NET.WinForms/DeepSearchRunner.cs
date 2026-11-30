using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;
using AntiDupl.NET.Deep.Core;
using AntiDupl.NET.Deep.Extensions;
using AntiDupl.NET.Deep.Infra;
using AntiDupl.NET.Deep.Logging;
using AntiDupl.NET.Deep.Models;
using Microsoft.Extensions.DependencyInjection;

namespace AntiDupl.NET.WinForms
{
    internal static class DeepSearchRunner
    {
        private static string ModelsDirectory => Path.Combine(AppContext.BaseDirectory, "models");

        public static string FindDinov2Model(Options options) => ExistingModel(options.dinov2ModelPath,
            "Dinov2ModelPath", DeepModelManager.GetDefaultDinov2Path(ModelsDirectory));

        public static string FindLightGlueModel(Options options) => ExistingModel(options.lightGlueModelPath,
            "LightGlueModelPath", DeepModelManager.GetDefaultLightGluePath(ModelsDirectory));

        private static string ExistingModel(string preferred, string wpfProperty, string defaultPath)
        {
            if (!string.IsNullOrWhiteSpace(preferred))
                return preferred;
            string wpfUser = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AntiDupl.NET", "user");
            foreach (string folder in new[] { Resources.UserPath, wpfUser })
            {
                string config = Path.Combine(folder, "configuration.xml");
                if (!File.Exists(config))
                    continue;
                try
                {
                    string path = (string)XDocument.Load(config).Root?.Element(wpfProperty);
                    if (File.Exists(path))
                        return path;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Xml.XmlException)
                {
                    // The WPF profile is optional.
                }
            }
            return defaultPath;
        }

        public static CoreResult[] Search(CoreLib core, Options options, string dinoPath,
            IProgress<DeepProgress> progress, CancellationToken token)
        {
            string modelsDir = ModelsDirectory;
            var settings = new DeepSettings
            {
                Dinov2ModelPath = dinoPath,
                LightGlueModelPath = FindLightGlueModel(options),
                GeometricCheckEnabled = options.deepVerifyWithLightGlue,
                DistanceThreshold = (float)Math.Clamp(options.deepDistancePercent, 0m, 100m) / 100f
            };
            using ServiceProvider services = new ServiceCollection().AddSingleton(core)
                .AddDeepSearch(() => (modelsDir, Path.Combine(Resources.UserPath, "deep"), Path.Combine(Resources.UserPath, "logs")))
                .BuildServiceProvider();
            if (settings.GeometricCheckEnabled && !File.Exists(settings.LightGlueModelPath))
            {
                if (!string.IsNullOrWhiteSpace(options.lightGlueModelPath))
                    throw new FileNotFoundException(settings.LightGlueModelPath);
                DeepModelManager.DownloadModel(DeepModelManager.LightGluePipelineUrl, settings.LightGlueModelPath,
                    services.GetRequiredService<IDeepLogger>(), progress, token);
            }

            return services.GetRequiredService<DeepSearchService>().Search(settings, progress, token)
                .Select(pair =>
                {
                    var native = new CoreDll.adResultW
                    {
                        type = CoreDll.ResultType.DuplImagePair,
                        first = Image(pair.Path1, pair.Size1, pair.Time1, pair.Width1, pair.Height1, pair.Bluring1, pair.Blockiness1),
                        second = Image(pair.Path2, pair.Size2, pair.Time2, pair.Width2, pair.Height2, pair.Bluring2, pair.Blockiness2),
                        difference = Math.Round((1 - pair.Similarity) * 100, 1),
                        group = new IntPtr(pair.GroupId)
                    };
                    return new CoreResult(ref native);
                }).ToArray();
        }

        private static CoreDll.adImageInfoW Image(string path, long size, long time, int width, int height, double blurring, double blockiness)
        {
            return new CoreDll.adImageInfoW
            {
                path = path, size = (ulong)Math.Max(0, size), time = (ulong)Math.Max(0, time),
                width = (uint)Math.Max(0, width), height = (uint)Math.Max(0, height),
                blurring = blurring, blockiness = blockiness,
                exifInfo = new CoreDll.adImageExifW { isEmpty = CoreDll.TRUE }
            };
        }
    }
}
