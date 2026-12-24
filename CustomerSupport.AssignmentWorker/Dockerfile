FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props ./
COPY CustomerSupport.Contracts/CustomerSupport.Contracts.csproj CustomerSupport.Contracts/
COPY CustomerSupport.AssignmentWorker/CustomerSupport.AssignmentWorker.csproj CustomerSupport.AssignmentWorker/
RUN dotnet restore CustomerSupport.AssignmentWorker/CustomerSupport.AssignmentWorker.csproj

COPY CustomerSupport.Contracts/ CustomerSupport.Contracts/
COPY CustomerSupport.AssignmentWorker/ CustomerSupport.AssignmentWorker/
RUN dotnet publish CustomerSupport.AssignmentWorker/CustomerSupport.AssignmentWorker.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "CustomerSupport.AssignmentWorker.dll"]
