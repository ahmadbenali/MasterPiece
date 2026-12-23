# stage 1: build the app
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/NorthBank.Web/NorthBank.Web.csproj src/NorthBank.Web/
RUN dotnet restore src/NorthBank.Web/NorthBank.Web.csproj
COPY src/ src/
RUN dotnet publish src/NorthBank.Web/NorthBank.Web.csproj -c Release -o /app --no-restore

# stage 2: run the app
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "NorthBank.Web.dll"]