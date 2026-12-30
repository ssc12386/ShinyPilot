using System.Reflection;
[assembly: AssemblyVersion(Release.File)]
[assembly: AssemblyFileVersion(Release.File)]
[assembly: AssemblyInformationalVersion(Release.File)]
// Player release number stays fixed unless explicitly changed.
static class Release {
 public const string Name="0.0.1", File=Name+".0";
}
