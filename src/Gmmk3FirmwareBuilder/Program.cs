// Gmmk3FirmwareBuilder: window for choosing patches, version number and Fn combinations of your own firmware build.
// It writes a configuration file and starts build_firmware.py and test_firmware.py in WSL. It never flashes the keyboard.
namespace Gmmk3FirmwareBuilder;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        string? root = Repository.Find();
        if (root == null)
        {
            MessageBox.Show(Texts.Pick("The folder of the repository was not found. Start the program from there.",
                "Der Ordner des Repositorys wurde nicht gefunden. Starte das Programm von dort aus."), "Gmmk3FirmwareBuilder", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Application.Run(new MainForm(root, args.FirstOrDefault()));
    }
}

internal static class Repository
{
    public const string BuildScript = "helper-scripts/build/build_firmware.py";
    public const string TestScript = "helper-scripts/build/test_firmware.py";

    /// <summary>Main folder of the repository, searched upwards from the program and from the current folder.</summary>
    public static string? Find()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            for (DirectoryInfo? d = new(start); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, BuildScript))) return d.FullName;
        return null;
    }
}
