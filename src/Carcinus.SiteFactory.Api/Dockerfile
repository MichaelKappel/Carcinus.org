FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Directory.Build.props ./src/
COPY src/Carcinus.Domain/Carcinus.Domain.csproj ./src/Carcinus.Domain/
COPY src/Carcinus.Application/Carcinus.Application.csproj ./src/Carcinus.Application/
COPY src/Carcinus.Infrastructure/Carcinus.Infrastructure.csproj ./src/Carcinus.Infrastructure/
COPY src/Carcinus.SiteFactory.Api/Carcinus.SiteFactory.Api.csproj ./src/Carcinus.SiteFactory.Api/

WORKDIR /src/src/Carcinus.SiteFactory.Api
RUN dotnet restore

WORKDIR /src
COPY src/ .

WORKDIR /src/src/Carcinus.SiteFactory.Api
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

ENTRYPOINT ["dotnet", "Carcinus.SiteFactory.Api.dll"]
