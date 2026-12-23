# GrainStock Pro API - Multi-Stage Production Dockerfile
# Targets net9.0 (update to 10.0 when migrating GrainStockPro.Api.csproj to net10.0)
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY GrainStockPro.Api/GrainStockPro.Api.csproj GrainStockPro.Api/
RUN dotnet restore GrainStockPro.Api/GrainStockPro.Api.csproj

COPY GrainStockPro.Api/ GrainStockPro.Api/
WORKDIR /src/GrainStockPro.Api
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Required native libraries for QuestPDF / SkiaSharp rendering on Linux
RUN apt-get update && apt-get install -y --no-install-recommends \
    libfontconfig1 \
    libfreetype6 \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "GrainStockPro.Api.dll"]
