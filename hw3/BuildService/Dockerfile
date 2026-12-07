FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY BuildService/BuildService.csproj BuildService/
RUN dotnet restore BuildService/BuildService.csproj
COPY BuildService/ BuildService/
RUN dotnet publish BuildService/BuildService.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "BuildService.dll"]
