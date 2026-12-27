FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /quelle
COPY src/ngBVA.Daten/ngBVA.Daten.csproj src/ngBVA.Daten/
COPY src/ngBVA.Service/ngBVA.Service.csproj src/ngBVA.Service/
RUN dotnet restore src/ngBVA.Service
COPY src/ src/
RUN dotnet publish src/ngBVA.Service -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ngBVA.Service.dll"]
