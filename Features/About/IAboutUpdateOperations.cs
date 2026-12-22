using System;
using System.Threading.Tasks;
using KillerScan.Services;

namespace KillerScan.Features.About
{
    /// <summary>The release network and process boundary used by the About update action.</summary>
    internal interface IAboutUpdateOperations
    {
        /// <summary>The newer release's tag, or null when there is none. Throws when the check fails.</summary>
        Task<string?> CheckAsync(Version? current);
        Task<string> DownloadAsync(string tag);
        void StartSwap(string path, string version);
    }

    internal sealed class SystemAboutUpdateOperations : IAboutUpdateOperations
    {
        internal static readonly SystemAboutUpdateOperations Instance = new();
        public Task<string?> CheckAsync(Version? current) => UpdateService.LatestAsync(current);
        public Task<string> DownloadAsync(string tag) => UpdateService.DownloadAsync(tag);
        public void StartSwap(string path, string version) => UpdateService.StartSwap(path, version);
    }
}
