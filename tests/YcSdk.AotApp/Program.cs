using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using YcSdk.AotApp;

// Usage: YcSdk.AotApp <server address> <CA certificate, PEM>. The exit code is the number of failed checks.
Console.WriteLine($"dynamic code: {RuntimeFeature.IsDynamicCodeSupported}");
using var ca = X509CertificateLoader.LoadCertificateFromFile(args[1]);
return await Checks.RunAsync(new Uri(args[0]), ca, Console.Out);
