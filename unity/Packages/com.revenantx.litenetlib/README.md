# LiteNetLib for the Unity client

`Runtime/LiteNetLib.dll` is `lib/netstandard2.1/LiteNetLib.dll` from the NuGet package
[LiteNetLib 2.1.5](https://www.nuget.org/packages/LiteNetLib/2.1.5) by Ruslan Pyrch, unchanged (MIT, `LICENSE.md`).

- SHA-256: `bda3bdde99cc8ea73932831bf84b090b1b00800ca709c4aed7014b8303fec6f3`, the same file `dotnet restore`
  puts in the NuGet cache for the server and the headless clients (checked on both build machines, 2026-12-21).
- Keep it at the version `sim/HollowCrown.Client/HollowCrown.Client.csproj` pins: the Unity client and the server
  must speak the same LiteNetLib. To update: bump the csproj, restore, copy the new netstandard2.1 DLL here, update
  this file's version, hash and `package.json`.
- A DLL rather than sources: one build of the library for every client, the one the tests run against.
