# Building from Source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build. A normal build also needs the **.NET 8 Desktop Runtime** to run.

```
dotnet build -c Release
```

Destination helper tests:

```
dotnet test Meldii.Tests\Meldii.Tests.csproj -c Release
```

Both publish commands write exactly one file, `Meldii.exe`. No `.pdb` is written next to it.

Framework-dependent (smaller exe, not trimmed, still needs the .NET 8 Desktop Runtime):

```
dotnet publish -c Release -p:PublishProfile=SingleFile
```

The exe is written to `publish\`.

Self-contained (larger exe, not trimmed, no separate runtime install). The WPF native libraries are inside the exe:

```
dotnet publish -c Release -p:PublishProfile=SingleFileSelfContained
```

The exe is written to `publish-selfcontained\`.

[Back to README](../README.md)
