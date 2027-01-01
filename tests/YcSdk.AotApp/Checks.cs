using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Google.Rpc;
using Grpc.Core;
using Grpc.Net.Client;
using YcSdk.Compute.V1.Instancegroup;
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
        await CheckAsync("a client without an SDK is rejected", () => Task.FromResult(
            Error<ArgumentNullException>(() => new InstanceGroupClient(null!)) is { ParamName: "sdk" }));
        await CheckAsync("a null request is rejected", () => Task.FromResult(
            Error<ArgumentNullException>(() => Groups.CreateAsync(null!)) is { ParamName: "request" }));
        await CheckAsync("a missing required field is rejected", () => Task.FromResult(
            Error<ArgumentException>(() => Groups.CreateAsync(new CreateInstanceGroupRequest())) is
            {
                ParamName: "request",
                Message: var message,
            } && message.StartsWith(
                "yandex.cloud.compute.v1.instancegroup.CreateInstanceGroupRequest: required field \"folder_id\" is not set")));
        await CheckAsync("a missing nested field is rejected with its path", () =>
        {
            var request = GroupRequest();
            request.InstanceTemplate.ResourcesSpec = null;
            return Task.FromResult(Error<ArgumentException>(() => Groups.CreateAsync(request))!
                .Message.Contains("\"instance_template.resources_spec\""));
        });
        await CheckAsync("a complete request passes", () => Task.FromResult(
            Error<NotImplementedException>(() => Groups.CreateAsync(GroupRequest())) is not null));
        await CheckAsync("required fields are not checked under an update mask", () =>
        {
            var request = new UpdateInstanceGroupRequest { InstanceGroupId = "id", Name = "new" };
            var strict = Error<ArgumentException>(() => Groups.UpdateAsync(request));
            request.UpdateMask = new FieldMask { Paths = { "name" } };
            return Task.FromResult(strict is not null
                && Error<NotImplementedException>(() => Groups.UpdateAsync(request)) is not null);
        });
        await CheckAsync("streams and helpers check the request at once", () => Task.FromResult(
            Error<ArgumentException>(() => Groups.ListAllAsync(new ListInstanceGroupsRequest())) is not null
            && Error<ArgumentException>(() =>
                Groups.ResolveIdAsync(new ListInstanceGroupsRequest { FolderId = "f" }, "")) is { ParamName: "name" }));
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

    private static InstanceGroupClient Groups { get; } = new(new Sdk());

    private static CreateInstanceGroupRequest GroupRequest() => new()
    {
        FolderId = "folder",
        ServiceAccountId = "account",
        InstanceTemplate = new InstanceTemplate
        {
            PlatformId = "standard-v3",
            ResourcesSpec = new ResourcesSpec { Memory = 1, Cores = 2 },
        },
        ScalePolicy = new ScalePolicy(),
        DeployPolicy = new DeployPolicy(),
        AllocationPolicy = new AllocationPolicy(),
    };

    /// <summary>The exception of this very type thrown by the call itself, before any task.</summary>
    private static T? Error<T>(Func<object> call)
        where T : Exception
    {
        try
        {
            call();
            return null;
        }
        catch (Exception e) when (e.GetType() == typeof(T))
        {
            return (T)e;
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
