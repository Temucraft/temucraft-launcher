using System.Diagnostics;
using Launcher.Core;

namespace Launcher.App;

/// <summary>
/// The game items of <see cref="Launcher.Core.ClientInfo"/> (sent like the other defaults, listed in the login window):
/// which game the player picked (Live or PTR), whether HD character models are on, and the crash helper's version
/// (version.dll next to Wow.exe). The server keeps the newest per game account so game masters see them in .pinfo.
/// </summary>
public partial class MainWindow
{
    string? GameInfoValue(string key)
    {
        try
        {
            switch (key)
            {
                case "game":
                    return IsPtr ? "PTR" : "Live";
                case "hdModels":
                {
                    int hd = HdParts().Count;
                    return hd == 0 ? "off" : hd == HdModels.Parts.Length ? "on" : $"on ({hd} of {HdModels.Parts.Length})";
                }
                case "crashHelper":
                {
                    string dll = Folder.Length > 0 ? Path.Combine(Folder, "version.dll") : "";
                    if (dll.Length == 0 || !File.Exists(dll)) return "not installed";
                    string? version = FileVersionInfo.GetVersionInfo(dll).FileVersion;
                    return string.IsNullOrWhiteSpace(version) ? "installed" : version.Trim();
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Logger.Warning($"Couldn't read {key} to send to the server", error);
        }
        return null;
    }
}
