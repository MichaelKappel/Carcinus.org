FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Directory.Build.props ./src/
COPY src/Carcinus.Domain/Carcinus.Domain.csproj ./src/Carcinus.Domain/
COPY src/Carcinus.Application/Carcinus.Application.csproj ./src/Carcinus.Application/
COPY src/Carcinus.Infrastructure/Carcinus.Infrastructure.csproj ./src/Carcinus.Infrastructure/
COPY src/Carcinus.Web/Carcinus.Web.csproj ./src/Carcinus.Web/

WORKDIR /src/src/Carcinus.Web
RUN dotnet restore

WORKDIR /src
COPY src/ .

WORKDIR /src/src/Carcinus.Web
RUN dotnet publish -c Release -o /app --no-restore /p:TypeScriptBuild=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

ENTRYPOINT ["dotnet", "Carcinus.Web.dll"]
