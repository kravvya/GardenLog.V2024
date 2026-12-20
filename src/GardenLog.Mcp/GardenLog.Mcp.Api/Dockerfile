FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER app
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY . .
RUN dotnet restore "src/GardenLog.Mcp/GardenLog.Mcp.Api/GardenLog.Mcp.Api.csproj"
RUN dotnet build "src/GardenLog.Mcp/GardenLog.Mcp.Api/GardenLog.Mcp.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "src/GardenLog.Mcp/GardenLog.Mcp.Api/GardenLog.Mcp.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "GardenLog.Mcp.Api.dll"]