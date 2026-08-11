FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Nuvexa.Api/Nuvexa.Api.csproj -c Release -o /app --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN adduser --disabled-password --home /app nuvexa && mkdir -p /app/media && chown -R nuvexa:nuvexa /app
USER nuvexa
COPY --from=build --chown=nuvexa:nuvexa /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Nuvexa.Api.dll"]
