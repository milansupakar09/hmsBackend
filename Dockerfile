# HMS API - .NET 10
#
# Build:  docker build -t hms-api .
# Run:    docker run -d --name hms -p 8080:8080 \
#           -e ConnectionStrings__DefaultConnection="Server=...;Database=HMS;User Id=...;Password=...;TrustServerCertificate=true" \
#           -e Jwt__Key="<at least 32 random characters>" \
#           -v hms-data:/app/data \
#           hms-api
#
# Secrets are passed as environment variables at run time; none are baked into the image.
# Database migrations are not run by the container: apply them with Update-Database / dotnet ef first.

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, so the package layer is cached until the .csproj changes
COPY HMS/HMS.csproj HMS/
RUN dotnet restore HMS/HMS.csproj

COPY HMS/ HMS/
RUN dotnet publish HMS/HMS.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
# Regular (Ubuntu-based) ASP.NET image: includes ICU (invoices use the en-IN culture) and tzdata
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    # Hotel's local time: "today", financial year and restaurant opening hours depend on it
    TZ=Asia/Kolkata \
    # Writable storage inside the container (instead of the Windows paths in appsettings.json)
    FileStorage__HotelRoomImagePath=/app/data/room-images \
    Email__PickupDirectory=/app/data/mail-outbox

# Data folder owned by the non-root user the image runs as
RUN mkdir -p /app/data/room-images /app/data/mail-outbox && chown -R $APP_UID /app/data
VOLUME /app/data

COPY --from=build /app/publish .

# The published .pdb stays in the image: Swagger groups endpoints by module folder using it
USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "HMS.dll"]
