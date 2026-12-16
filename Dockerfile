FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Uygulama/.config/dotnet-tools.json Uygulama/.config/dotnet-tools.json
COPY Uygulama/CapYandal.Web/CapYandal.Web.csproj Uygulama/CapYandal.Web/
RUN dotnet tool restore --tool-manifest Uygulama/.config/dotnet-tools.json && dotnet restore Uygulama/CapYandal.Web/CapYandal.Web.csproj
COPY Uygulama/CapYandal.Web Uygulama/CapYandal.Web/
RUN dotnet publish Uygulama/CapYandal.Web/CapYandal.Web.csproj -c Release --no-restore -o /publish

FROM build AS bootstrap
COPY Docker/Kurulum Docker/Kurulum
COPY Gelistirme/Veri/2026-2027-resmi-katalog.json /kurulum/Veri/2026-2027-resmi-katalog.json
RUN dotnet publish Docker/Kurulum/Kurulum.csproj -c Release -o /kurulum
ENTRYPOINT ["dotnet", "/kurulum/Kurulum.dll"]

FROM build AS migrate
ENV ASPNETCORE_ENVIRONMENT=Development
WORKDIR /src/Uygulama
ENTRYPOINT ["dotnet", "ef", "database", "update", "--project", "CapYandal.Web", "--configuration", "Release", "--no-build"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS web
WORKDIR /app
COPY --from=build /publish .
RUN mkdir /data && chown app:app /data
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "CapYandal.Web.dll"]
