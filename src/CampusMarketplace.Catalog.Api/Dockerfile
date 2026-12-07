FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore "src/CampusMarketplace.Catalog.Api/CampusMarketplace.Catalog.Api.csproj"
RUN dotnet publish "src/CampusMarketplace.Catalog.Api/CampusMarketplace.Catalog.Api.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
# Uploads are written under App_Data; the non-root user needs to own that folder.
RUN mkdir -p /app/App_Data && chown -R $APP_UID /app/App_Data
USER $APP_UID
ENTRYPOINT ["dotnet", "CampusMarketplace.Catalog.Api.dll"]
