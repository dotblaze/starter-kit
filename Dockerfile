FROM node:22-bookworm-slim AS assets
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY resources ./resources
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY StarterKit.csproj ./
RUN dotnet restore StarterKit.csproj
COPY . .
COPY --from=assets /src/wwwroot/build ./wwwroot/build
RUN dotnet publish StarterKit.csproj --configuration Release --no-restore \
    --output /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out .
RUN mkdir -p database storage && chown app:app database storage
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
CMD ["dotnet", "StarterKit.dll"]
