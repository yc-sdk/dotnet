# yc-sdk/dotnet

Evergreen Yandex Cloud SDK for .NET: one NuGet package, `YcSdk`, generated from
[yandex-cloud/cloudapi](https://github.com/yandex-cloud/cloudapi) and compatible with Native AOT.
Work in progress, not published yet.

## Requirements

.NET 10 on Linux (glibc or musl), macOS or Windows. The SDK does not work in Yandex Cloud Functions until they get a
.NET 10 runtime.

## Development

```sh
git clone --recurse-submodules https://github.com/yc-sdk/dotnet.git
cd dotnet
dotnet build -c Release
dotnet test -c Release
bash tests/aot.sh   # needs the Native AOT prerequisites: https://aka.ms/nativeaot-prerequisites
```

## License

MIT, see [LICENSE](https://github.com/yc-sdk/dotnet/blob/main/LICENSE). Generated code includes material from
cloudapi, see [NOTICE](https://github.com/yc-sdk/dotnet/blob/main/NOTICE).
