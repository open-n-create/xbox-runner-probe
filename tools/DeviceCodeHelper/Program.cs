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
        // All Xbox Live clients live on the legacy Live system
        // (login.live.com), not in the modern sign-in directory, so
        // MSAL cannot start a device-code flow for them. Use a public
        // client that IS in the modern directory; the Microsoft account
        // it puts in Windows is the same account, and that is what the
        // Xbox app's broker looks for.
        string clientId = "04b07795-8ddb-461a-bbee-02f9e1bf7b46"; // Azure CLI public client
        var app = PublicClientApplicationBuilder.Create(clientId)
            .WithAuthority("https://login.microsoftonline.com/common")
            .WithBroker(new BrokerOptions(BrokerOptions.OperatingSystems.Windows))
            .WithRedirectUri("ms-appx-web://microsoft.authhost/")
            .Build();
        string[] scopes = new[] { "openid", "profile", "offline_access" }; // Basic sign-in scopes only: ARM blocks personal accounts, user.read trips first-party consent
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
                Console.WriteLine("DEVICE_CODE: " + dc.UserCode);
                Console.WriteLine("VERIFY_URL: " + dc.VerificationUrl);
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
