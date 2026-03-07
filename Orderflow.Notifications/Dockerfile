# Esta fase se usa cuando se ejecuta desde VS en modo rápido (valor predeterminado para la configuración de depuración)
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS base
USER $APP_UID
WORKDIR /app


# Esta fase se usa para compilar el proyecto de servicio
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Directory.Packages.props", "."]
COPY ["Orderflow.Notifications/Orderflow.Notifications.csproj", "Orderflow.Notifications/"]
COPY ["Orderflow.ServiceDefaults/Orderflow.ServiceDefaults.csproj", "Orderflow.ServiceDefaults/"]
COPY ["Orderflow.Shared/Orderflow.Shared.csproj", "Orderflow.Shared/"]
RUN dotnet restore "./Orderflow.Notifications/Orderflow.Notifications.csproj"
COPY . .
WORKDIR "/src/Orderflow.Notifications"
RUN dotnet build "./Orderflow.Notifications.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Esta fase se usa para publicar el proyecto de servicio que se copiará en la fase final.
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Orderflow.Notifications.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# Esta fase se usa en producción o cuando se ejecuta desde VS en modo normal (valor predeterminado cuando no se usa la configuración de depuración)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Orderflow.Notifications.dll"]
