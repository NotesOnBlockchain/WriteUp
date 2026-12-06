# WriteUp

An open-source application to create self-spend BTC transactions with a custom output. The custom output can hold up to 80 bytes as a message. You can write anything up on the blockchain.

# [Download WriteUp](https://github.com/NotesOnBlockchain/WriteUp/releases)

Releases include a Windows installer (`.msi`), a Debian/Ubuntu package (`.deb`) and a portable Linux build (`.tar.gz`). See [VERIFYING.md](VERIFYING.md) to check that your download is authentic.

<br>

# Build From Source Code

## Requirements

- [Git](https://git-scm.com/downloads)
- [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download) and the .NET 8 runtime

## Clone Repo, Build and Run
```sh
   git clone https://github.com/NotesOnBlockchain/WriteUp.git
   cd WriteUp
   dotnet build
   dotnet run --project WriteUpProject.Desktop
```

# Example OP_RETURN

If a transaction contains:

```sh
OP_RETURN 48656c6c6f20576f726c64
```

The decoded message will be:
```sh
"Hello World"
```
