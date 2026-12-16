FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/QueryMind.Api/QueryMind.Api.csproj src/QueryMind.Api/
RUN dotnet restore src/QueryMind.Api
COPY src/ src/
RUN dotnet publish src/QueryMind.Api -c Release -o /app --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet","QueryMind.Api.dll"]
