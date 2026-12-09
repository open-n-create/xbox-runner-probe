// Runs INSIDE the Xbox app package (via Invoke-CommandInDesktopPackage).
// C# version of tools/signin-check.ps1: asks the Xbox app's broker for the
// default signed-in user after the relay sign-in.
//
// Why C# instead of PowerShell: the PowerShell check stalled twice with
// "in-package output file never appeared (240s)" and no stage markers at
// all, even after the warm-up + poll fix. A console app runs on an MTA
// thread, so awaiting the WinRT async call cannot deadlock the way a
// PowerShell STA wait can, and every stage is printed to stdout.
//
// Usage: BrokerCheck.exe <output-json-path>
// Writes {"userFound","xuid","gamertag","error","timestamp"} to the output
// path AND prints the same JSON to stdout, so the result is visible in the
// run log even if the file commit fails. Never writes tokens or signatures.
using Microsoft.GamePlatform.Services.Identity;
using Windows.Foundation;

var output = args.Length > 0
    ? args[0]
    : Path.Combine(Path.GetTempPath(), "broker-check-result.json");

bool userFound = false;
string? xuid = null;
string? gamertag = null;
string? error = null;
string timestamp = DateTime.UtcNow.ToString("o");

try
{
    Console.WriteLine("stage: creating manager");
    var init = new XboxAuthInitializationArgs("000000004424da1f", 704208617u);
    var manager = new XboxAuthManager(init);

    Console.WriteLine("stage: calling TryAddDefaultUserSilentlyAsync");
    var op = manager.TryAddDefaultUserSilentlyAsync();
    var deadline = DateTime.UtcNow.AddSeconds(60);
    while (op.Status == AsyncStatus.Started)
    {
        if (DateTime.UtcNow > deadline)
        {
            throw new TimeoutException("TryAddDefaultUserSilentlyAsync timed out after 60s");
        }
        Thread.Sleep(500);
    }

    Console.WriteLine("stage: user returned, status=" + op.Status);
    if (op.Status == AsyncStatus.Completed)
    {
        User? user = op.GetResults();
        if (user is not null && !string.IsNullOrEmpty(user.XuidStr))
        {
            userFound = true;
            xuid = user.XuidStr;
            gamertag = user.Gamertag;
        }
        else
        {
            error = "No Xbox app account is signed in";
        }
    }
    else if (op.Status == AsyncStatus.Error)
    {
        error = "Async error: " + op.ErrorCode;
    }
    else
    {
        error = "Async operation canceled";
    }
}
catch (Exception ex)
{
    error = ex.GetType().Name + ": " + ex.Message;
}

Console.WriteLine("stage: writing output");
var json = "{\"userFound\":" + (userFound ? "true" : "false")
    + ",\"xuid\":" + JsonStr(xuid)
    + ",\"gamertag\":" + JsonStr(gamertag)
    + ",\"error\":" + JsonStr(error)
    + ",\"timestamp\":" + JsonStr(timestamp) + "}";
File.WriteAllText(output, json);
Console.WriteLine(json);
return 0;

static string JsonStr(string? s)
{
    if (s is null) return "null";
    return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + "\"";
}
