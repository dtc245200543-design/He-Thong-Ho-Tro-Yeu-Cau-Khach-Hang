FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props ./
COPY CustomerSupport.Contracts/CustomerSupport.Contracts.csproj CustomerSupport.Contracts/
COPY CustomerSupport.SupportApi/CustomerSupport.SupportApi.csproj CustomerSupport.SupportApi/
RUN dotnet restore CustomerSupport.SupportApi/CustomerSupport.SupportApi.csproj

COPY CustomerSupport.Contracts/ CustomerSupport.Contracts/
COPY CustomerSupport.SupportApi/ CustomerSupport.SupportApi/
RUN dotnet publish CustomerSupport.SupportApi/CustomerSupport.SupportApi.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=30s --retries=12 \
    CMD curl --fail --silent http://127.0.0.1:8080/health || exit 1
ENTRYPOINT ["dotnet", "CustomerSupport.SupportApi.dll"]
