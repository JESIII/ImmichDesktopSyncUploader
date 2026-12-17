using ImmichUploader;
using Xunit;

namespace ImmichUploader.Tests;

public class AutoStartTests
{
    [Fact]
    public void BuildCommand_QuotesExeAndAddsTrayOnlyWhenMinimized()
    {
        Assert.Equal("\"C:\\Apps\\ImmichUploader.exe\"", AutoStart.BuildCommand(@"C:\Apps\ImmichUploader.exe", false));
        Assert.Equal("\"C:\\Apps\\ImmichUploader.exe\" --tray", AutoStart.BuildCommand(@"C:\Apps\ImmichUploader.exe", true));
    }

    [Fact]
    public void ParseExecutablePath_HandlesQuotedAndUnquotedCommands()
    {
        Assert.Equal(@"C:\Apps\ImmichUploader.exe", AutoStart.ParseExecutablePath("\"C:\\Apps\\ImmichUploader.exe\" --tray"));
        Assert.Equal(@"C:\Apps\ImmichUploader.exe", AutoStart.ParseExecutablePath("\"C:\\Apps\\ImmichUploader.exe\""));
        Assert.Equal(@"C:\Apps\ImmichUploader.exe", AutoStart.ParseExecutablePath(@"C:\Apps\ImmichUploader.exe --tray"));
        Assert.Null(AutoStart.ParseExecutablePath(""));
    }

    [Fact]
    public void ResolveExecutablePath_PrefersApphostOverDotnetHost()
    {
        var dir = Path.Combine(Path.GetTempPath(), "immich-autostart-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var apphost = Path.Combine(dir, "ImmichUploader.exe");
            File.WriteAllText(apphost, "stub");
            var dotnet = Path.Combine(dir, "dotnet.exe");

            Assert.Equal(apphost, AutoStart.ResolveExecutablePath(dotnet, dir));
            Assert.Equal(@"C:\Tools\ImmichUploader.exe", AutoStart.ResolveExecutablePath(@"C:\Tools\ImmichUploader.exe", dir));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
