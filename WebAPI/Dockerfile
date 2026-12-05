# Build context: depo kökü (docker build -f WebAPI/Dockerfile .)

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Önce sadece proje dosyaları kopyalanır; kaynak kod değişse de restore katmanı cache'ten gelir.
COPY ["WebAPI/WebAPI.csproj", "WebAPI/"]
COPY ["Application/ApplicationService.csproj", "Application/"]
COPY ["Domain/Domain.csproj", "Domain/"]
COPY ["Infrastructure/Infrastructure.csproj", "Infrastructure/"]
COPY ["Persistence/Persistence.csproj", "Persistence/"]
COPY ["Shared/Shared.csproj", "Shared/"]
RUN dotnet restore "WebAPI/WebAPI.csproj"

COPY . .
RUN dotnet publish "WebAPI/WebAPI.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

# Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Uygulama root olmayan "app" kullanıcısıyla çalışır; Serilog dosya log'ları için yazılabilir klasör.
RUN mkdir -p /app/Logs && chown -R $APP_UID /app/Logs

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "WebAPI.dll"]
