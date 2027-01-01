using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Google.Rpc;
using Grpc.Core;
using Grpc.Net.Client;
using Status = Google.Rpc.Status;

namespace YcSdk.AotApp;

/// <summary>
/// What an application with the SDK must be able to do. Runs twice against the same fake server: under JIT inside
/// YcSdk.Tests, which compiles this file too, and in the Native AOT binary.
/// </summary>
internal static class Checks
{
    private static readonly Method<StringValue, Status> Probe = new(
        MethodType.Unary,
        "yc.test.Probe",
        "Get",
        Marshallers.Create(m => m.ToByteArray(), StringValue.Parser.ParseFrom),
        Marshallers.Create(m => m.ToByteArray(), Status.Parser.ParseFrom));

    /// <summary>Writes a line per check and returns the number of failed ones.</summary>
    public static async Task<int> RunAsync(Uri address, X509Certificate2 ca, TextWriter log)
    {
        var failed = 0;
        await CheckAsync("unary call over TLS, Any unpacked", async () =>
        {
            var status = await CallAsync(address, ca);
            return status.Message == "ping" && status.Details.Single().Unpack<ErrorInfo>().Reason == "PROBE";
        });
        await CheckAsync("a server with an unknown CA is rejected", async () =>
        {
            try
            {
                await CallAsync(address, ca: null);
                return false;
            }
            catch (RpcException e)
            {
                return e.StatusCode == StatusCode.Internal;
            }
        });
        return failed;

        async Task CheckAsync(string name, Func<Task<bool>> check)
        {
            string result;
            try
            {
                result = await check() ? "PASS" : "FAIL";
            }
            catch (Exception e)
            {
                result = $"FAIL ({e})";
            }

            if (result != "PASS")
            {
                failed++;
            }

            await log.WriteLineAsync($"{name}: {result}");
        }
    }

    private static async Task<Status> CallAsync(Uri address, X509Certificate2? ca)
    {
        var handler = new SocketsHttpHandler { EnableMultipleHttp2Connections = true };
        if (ca is not null)
        {
            handler.SslOptions = new SslClientAuthenticationOptions
            {
                CertificateChainPolicy = new X509ChainPolicy
                {
                    TrustMode = X509ChainTrustMode.CustomRootTrust,
                    RevocationMode = X509RevocationMode.NoCheck,
                    CustomTrustStore = { ca },
                },
            };
        }

        using var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions
        {
            HttpClient = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan },
            DisposeHttpClient = true,
        });
        var options = new CallOptions(deadline: DateTime.UtcNow.AddSeconds(30));
        using var call = channel.CreateCallInvoker()
            .AsyncUnaryCall(Probe, host: null, options, new StringValue { Value = "ping" });
        return await call;
    }
}
