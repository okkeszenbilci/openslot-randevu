FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/OpenSlot.Api/OpenSlot.Api.csproj src/OpenSlot.Api/
RUN dotnet restore src/OpenSlot.Api/OpenSlot.Api.csproj
COPY src/OpenSlot.Api/ src/OpenSlot.Api/
RUN dotnet publish src/OpenSlot.Api/OpenSlot.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# Kök (root) olmayan kullanıcı: imajdaki "app" kullanıcısı (UID 1654). Uygulama diske yazmaz.
USER $APP_UID
ENTRYPOINT ["dotnet", "OpenSlot.Api.dll"]
