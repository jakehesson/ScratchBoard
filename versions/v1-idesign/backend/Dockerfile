FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY global.json NuGet.Config ./
COPY src/ScratchBoard.Utilities/ScratchBoard.Utilities.csproj src/ScratchBoard.Utilities/
COPY src/ScratchBoard.Resources/ScratchBoard.Resources.csproj src/ScratchBoard.Resources/
COPY src/ScratchBoard.ResourceAccess/ScratchBoard.ResourceAccess.csproj src/ScratchBoard.ResourceAccess/
COPY src/ScratchBoard.Engines/ScratchBoard.Engines.csproj src/ScratchBoard.Engines/
COPY src/ScratchBoard.Managers/ScratchBoard.Managers.csproj src/ScratchBoard.Managers/
COPY src/ScratchBoard.Api/ScratchBoard.Api.csproj src/ScratchBoard.Api/

RUN dotnet restore src/ScratchBoard.Api/ScratchBoard.Api.csproj

COPY src/ src/
RUN dotnet publish src/ScratchBoard.Api/ScratchBoard.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/data \
    && chown -R "$APP_UID":"$APP_UID" /app /app/data

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish ./

USER $APP_UID

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "ScratchBoard.Api.dll"]
