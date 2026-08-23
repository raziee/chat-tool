# Single image: React ClientApp + ASP.NET Core API

# --- Stage 1: build SPA into ChatTool.Api/wwwroot ---
FROM node:22-alpine AS spa
WORKDIR /src/ChatTool.Api/ClientApp
COPY ChatTool.Api/ClientApp/package*.json ./
RUN npm ci
COPY ChatTool.Api/ClientApp/ ./
RUN npm run build

# --- Stage 2: publish .NET (SPA already in wwwroot; ClientApp not needed) ---
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ChatTool.sln ./
COPY ChatTool.Core/ ChatTool.Core/
COPY ChatTool.Infrastructure/ ChatTool.Infrastructure/
COPY ChatTool.Api/ChatTool.Api.csproj ChatTool.Api/
COPY ChatTool.Api/Program.cs ChatTool.Api/
COPY ChatTool.Api/appsettings*.json ChatTool.Api/
COPY ChatTool.Api/Properties/ ChatTool.Api/Properties/
COPY --from=spa /src/ChatTool.Api/wwwroot ChatTool.Api/wwwroot/
RUN dotnet restore ChatTool.sln \
 && dotnet publish ChatTool.Api/ChatTool.Api.csproj -c Release -o /app /p:SkipSpaBuild=true

# --- Stage 3: runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /data /app/uploads
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "ChatTool.Api.dll"]
