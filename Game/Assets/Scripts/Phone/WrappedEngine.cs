using System.Collections.Generic;
using VoltstroStudios.UnityWebBrowser.Core.Engines;
using VoltstroStudios.UnityWebBrowser.Shared.Core;

namespace Together.Phone
{
    /// <summary>The game's browser, started through a small script that adds start-up switches to it (see MacBrowser):
    /// everything else about it is the real one.</summary>
    public class WrappedEngine : Engine
    {
        public Engine real;
        public string script;

        public override string GetEngineExecutableName() => real.GetEngineExecutableName();
        public override string GetEngineWorkingPath(VoltstroStudios.UnityWebBrowser.Shared.Core.Platform platform) => real.GetEngineWorkingPath(platform);
        public override string GetEngineAppPath(VoltstroStudios.UnityWebBrowser.Shared.Core.Platform platform) => script;
        public override IEnumerable<EnginePlatformFiles> EngineFiles => real.EngineFiles;
#pragma warning disable CS0672, CS0618
        public override string EngineFilesNotFoundError => null;
#pragma warning restore CS0672, CS0618
    }
}
