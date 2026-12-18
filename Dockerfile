# --- build stage: full SDK, compiles and publishes the API ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only the project file first and restore, so the restore layer
# is cached until dependencies change.
COPY src/BalloonBooking.Api/BalloonBooking.Api.csproj src/BalloonBooking.Api/
RUN dotnet restore src/BalloonBooking.Api/BalloonBooking.Api.csproj

COPY src/ src/
RUN dotnet publish src/BalloonBooking.Api/BalloonBooking.Api.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# --- runtime stage: ASP.NET runtime only, much smaller image ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Non-root user built into the official .NET images; the default port for it is 8080.
USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "BalloonBooking.Api.dll"]
