using YcSdk.Codegen;

namespace YcSdk.Tests.Codegen;

public class NamesTests
{
    [Theory]
    [InlineData("yandex/cloud/compute/v1/instance.proto", "YcSdk.Compute.V1")]
    [InlineData("yandex/cloud/compute/v1/instancegroup/instance_group.proto", "YcSdk.Compute.V1.Instancegroup")]
    [InlineData("yandex/cloud/ai/stt/v3/stt.proto", "YcSdk.Ai.Stt.V3")]
    [InlineData("yandex/cloud/ai/foundation_models/v1/x.proto", "YcSdk.Ai.FoundationModels.V1")]
    [InlineData("yandex/cloud/k8s/v1/cluster.proto", "YcSdk.K8s.V1")]
    [InlineData("yandex/cloud/validation.proto", "YcSdk")]
    public void Namespace_follows_the_folder(string path, string expected) =>
        Assert.Equal(expected, Names.Namespace(path));

    [Theory]
    [InlineData("yandex/other/v1/x.proto")]
    [InlineData("google/rpc/status.proto")]
    public void Path_outside_yandex_cloud_is_an_error(string path) =>
        Assert.Contains(path, Assert.Throws<GeneratorException>(() => Names.Namespace(path)).Message);

    [Theory]
    [InlineData("yandex/cloud/validation.proto", true)]
    [InlineData("yandex/cloud/api/operation.proto", true)]
    [InlineData("yandex/cloud/operation/operation.proto", true)]
    [InlineData("yandex/cloud/endpoint/api_endpoint.proto", true)]
    [InlineData("yandex/cloud/iam/v1/iam_token_service.proto", true)]
    [InlineData("yandex/cloud/iam/v1/role.proto", false)]
    [InlineData("yandex/cloud/access/access.proto", false)]
    public void Core_takes_only_its_own_files(string path, bool expected) => Assert.Equal(expected, Names.IsCore(path));
}
