# Ventanas

Ventanas is a software tool designed for managing windowed applications across multiple displays.

It runs as a local web application, so you can access its interface from your smartphone—or even better, from an old smartphone or a dusty tablet.

Ventanas lists all your open windows and allows you to move and focus them on any of your displays.

It works on Windows 11 and is written in C#. The graphical user interface is built with simple HTML, CSS, and JavaScript.

---

## Features

- Enumerates open windows and shows process/title information
- Move and focus windows to a specific monitor
- Web UI accessible from other devices on the same network

## Requirements

- Windows 11 (the app uses Windows APIs via P/Invoke)
- .NET 10 SDK to build/run from source

## Build & Run (development)

1. Clone the repository.
2. From the solution folder run:

```bash
# run with a custom port (example: 5005)
dotnet run --project com.steleaf.ventanas.web -- --port=5005
```

3. Open a browser (or your phone on the same network) and navigate to:

```
http://<host>:5005
```

Replace `<host>` with `localhost` (or the machine IP if accessing from another device).

## Publish (single-file executable)

To create a self-contained single-file executable for Windows x64:

```bash
dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true -p:PublishTrimmed=true
```

Run the produced `.exe` and pass `--port` or `--urls` to control the listening address:

```bash
./com.steleaf.ventanas.web.exe --port=5005
# or
./com.steleaf.ventanas.web.exe --urls "http://127.0.0.1:5005"
```

## Notes

- The project uses System.Drawing to convert native window icons to PNG. This is supported on Windows; running on non-Windows platforms is unsupported.
- The project includes a source-generated JSON context to improve AOT/trimming safety when publishing.