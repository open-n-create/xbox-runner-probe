// Requests a brokered device-code sign-in for the Xbox client id and
// waits for the user to complete it on another device.
// Writes ONLY the pairing code (code.json) and a success/username result
// (result.json). Tokens are never written to disk or printed.
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Broker;

class Program
{
    static async Task<int> Main(string[] args)
    {
        string codePath = args[0];
        string resultPath = args[1];
        // Xbox app client id for MSAL-style auth (used by Xbox auth
        // libraries with the consumers authority). The Live-only clients
        // 000000004424da1f and 0000000048183522 are not registered in
        // the login.microsoftonline.com consumers directory.
        string clientId = "000000004C12AE6F";
        var app = PublicClientApplicationBuilder.Create(clientId)
            .WithAuthority("https://login.microsoftonline.com/consumers")
            .WithBroker(new BrokerOptions(BrokerOptions.OperatingSystems.Windows))
            .WithRedirectUri("ms-appx-web://microsoft.authhost/")
            .Build();
        string[] scopes = new[] { "XboxLive.signin" };
        try
        {
            var result = await app.AcquireTokenWithDeviceCode(scopes, dc =>
            {
                var code = new
                {
                    user_code = dc.UserCode,
                    verification_uri = dc.VerificationUrl,
                    message = dc.Message,
                    expires_on = dc.ExpiresOn.ToString("o"),
                    request_id = Guid.NewGuid().ToString("N")
                };
                File.WriteAllText(codePath, JsonSerializer.Serialize(code));
                Console.WriteLine("DEVICE_CODE_WRITTEN");
                return Task.CompletedTask;
            }).ExecuteAsync();
            var ok = new
            {
                success = true,
                username = result.Account != null ? result.Account.Username : null
            };
            File.WriteAllText(resultPath, JsonSerializer.Serialize(ok));
            Console.WriteLine("TOKEN_ACQUIRED");
            return 0;
        }
        catch (Exception ex)
        {
            var err = new { success = false, error = ex.GetType().Name + ": " + ex.Message };
            File.WriteAllText(resultPath, JsonSerializer.Serialize(err));
            Console.WriteLine("ERROR: " + ex.Message);
            return 1;
        }
    }
}
