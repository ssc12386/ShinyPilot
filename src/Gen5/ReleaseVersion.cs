using System.Reflection;
[assembly: AssemblyVersion("1.0.15.5")]
[assembly: AssemblyFileVersion("1.0.15.5")]
[assembly: AssemblyProduct("Shiny Pilot")]
[assembly: AssemblyInformationalVersion(Release.File)]
// Player release number stays fixed unless explicitly changed.
static class Release {
 public const string Name="0.0.1", File=Name+".0";
}
