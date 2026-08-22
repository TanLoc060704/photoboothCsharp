# photoboothC

Ứng dụng WPF điều khiển Canon qua EDSDK, phát Live View qua WebSocket và upload ảnh lên Synology NAS thông qua ASP.NET Core API.

## Cấu trúc dự án

```text
photoboothC/
|-- Camera/          # Canon EDSDK, Live View và luồng chụp ảnh
|-- Contracts/       # DTO dùng bởi API và storage
|-- Controllers/     # ASP.NET Core API endpoints
|-- Networking/      # WebSocket và client upload ảnh
|-- Presentation/    # WPF MainWindow và UI logging
|-- Storage/         # WebDAV storage service và cấu hình NAS
|-- App.xaml         # WPF application
|-- Program.cs       # Khởi động ASP.NET Core và WPF
|-- appsettings.json # Cấu hình API/WebDAV
`-- photoboothC.csproj
```

Toàn bộ thao tác Canon EDSDK phải tiếp tục chạy qua camera STA dispatcher trong `Camera/MainWindow.Camera.cs`.
