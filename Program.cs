namespace PUKEYTrainer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--verify")
        {
            string exePath = args.Length > 1
                ? args[1]
                : Path.Combine(AppContext.BaseDirectory, "PUKEY_GODDESS_SHOT_TRICK", "Binaries", "Win64", "PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping.exe");
            Environment.ExitCode = TrainerEngine.RunOfflineSelfTest(exePath);
            return;
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
