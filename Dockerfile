FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/Fiscal.Api/Fiscal.Api.csproj src/Fiscal.Api/
RUN dotnet restore src/Fiscal.Api/Fiscal.Api.csproj
COPY src/ src/
RUN dotnet publish src/Fiscal.Api/Fiscal.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Fiscal.Api.dll"]
