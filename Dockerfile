# Stage 1: Build and publish API + Worker on .NET 10 SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY EventHorizon.slnx ./
COPY src/EventHorizon.Domain/EventHorizon.Domain.csproj src/EventHorizon.Domain/
COPY src/EventHorizon.Application/EventHorizon.Application.csproj src/EventHorizon.Application/
COPY src/EventHorizon.Infrastructure/EventHorizon.Infrastructure.csproj src/EventHorizon.Infrastructure/
COPY src/EventHorizon.Api/EventHorizon.Api.csproj src/EventHorizon.Api/
COPY src/EventHorizon.Worker/EventHorizon.Worker.csproj src/EventHorizon.Worker/
COPY tests/EventHorizon.UnitTests/EventHorizon.UnitTests.csproj tests/EventHorizon.UnitTests/

RUN dotnet restore EventHorizon.slnx

COPY src/ src/

RUN dotnet publish src/EventHorizon.Api/EventHorizon.Api.csproj -c Release -o /out/api --no-restore
RUN dotnet publish src/EventHorizon.Worker/EventHorizon.Worker.csproj -c Release -o /out/worker --no-restore

# Stage 2: Runtime image hosting API + Worker sharing persistent SQLite storage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN mkdir -p /var/data

COPY --from=build /out/api /app/api
COPY --from=build /out/worker /app/worker
COPY docker/entrypoint.sh /app/entrypoint.sh
RUN sed -i 's/\r$//' /app/entrypoint.sh && chmod +x /app/entrypoint.sh

ENV ASPNETCORE_ENVIRONMENT=Production
ENV EVENTHORIZON_DB_PROVIDER=Sqlite
ENV EVENTHORIZON_CONNECTION_STRING="Data Source=/var/data/eventhorizon.db"

EXPOSE 8080

ENTRYPOINT ["/app/entrypoint.sh"]
