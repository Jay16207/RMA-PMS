FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files first for layer caching
COPY CaPms.slnx ./
COPY src/CaPms.Domain/CaPms.Domain.csproj src/CaPms.Domain/
COPY src/CaPms.Application/CaPms.Application.csproj src/CaPms.Application/
COPY src/CaPms.Infrastructure/CaPms.Infrastructure.csproj src/CaPms.Infrastructure/
COPY src/CaPms.Api/CaPms.Api.csproj src/CaPms.Api/
RUN dotnet restore src/CaPms.Api/CaPms.Api.csproj

# Copy source and publish
COPY src/ src/
RUN dotnet publish src/CaPms.Api/CaPms.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN mkdir -p /var/lib/capms/vault /var/lib/capms/keys

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV Vault__RootPath=/var/lib/capms/vault
ENV CAPMS_KEYS_PATH=/var/lib/capms/keys
ENV CAPMS_AUTO_INIT_DB=true

EXPOSE 8080

# Render injects $PORT; bind Kestrel to 0.0.0.0:$PORT (default 8080)
CMD ["sh", "-c", "dotnet CaPms.Api.dll --urls http://0.0.0.0:${PORT:-8080}"]
