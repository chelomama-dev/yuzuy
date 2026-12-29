using Yuzuy.Cli;

Console.OutputEncoding = System.Text.Encoding.UTF8;
// No redirects: the token must only ever reach the configured host.
using var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
return await CliApp.RunAsync(args, CliHost.FromSystem(handler));
