# syntax=docker/dockerfile:1

# This Linux container cross-publishes the WPF application for Windows x64.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY photoboothC.csproj ./
RUN dotnet restore photoboothC.csproj \
    --runtime win-x64 \
    --property:EnableWindowsTargeting=true

COPY . ./
RUN dotnet publish photoboothC.csproj \
    --configuration Release \
    --runtime win-x64 \
    --self-contained true \
    --no-restore \
    --property:EnableWindowsTargeting=true \ 
    --output /app/publish

# Running this stage copies the Windows artifact to the Compose-mounted folder.
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS exporter
WORKDIR /app
COPY --from=build /app/publish ./publish
CMD ["sh", "-c", "mkdir -p /out && cp -a /app/publish/. /out/"]
