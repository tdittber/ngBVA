FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /quelle
COPY nuget.config ./
COPY pakete/ pakete/
COPY src/ngBVA.Vertraege/ngBVA.Vertraege.csproj src/ngBVA.Vertraege/
COPY src/ngBVA.Web/ngBVA.Web.csproj src/ngBVA.Web/
RUN dotnet restore src/ngBVA.Web
COPY src/ngBVA.Vertraege/ src/ngBVA.Vertraege/
COPY src/ngBVA.Web/ src/ngBVA.Web/
RUN dotnet publish src/ngBVA.Web -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ngBVA.Web.dll"]
