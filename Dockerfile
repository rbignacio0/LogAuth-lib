FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY ["src/LogAuth.Client/LogAuth.Client.csproj", "src/LogAuth.Client/"]
COPY ["src/LogAuth.Client.Sample/LogAuth.Client.Sample.csproj", "src/LogAuth.Client.Sample/"]
COPY ["src/LogAuth.Client.Tests/LogAuth.Client.Tests.csproj", "src/LogAuth.Client.Tests/"]
COPY login-template/ login-template/
RUN dotnet restore "src/LogAuth.Client.Sample/LogAuth.Client.Sample.csproj"
RUN dotnet restore "src/LogAuth.Client.Tests/LogAuth.Client.Tests.csproj"

COPY src/ src/
WORKDIR /src/src/LogAuth.Client.Tests
RUN dotnet test "LogAuth.Client.Tests.csproj" --configuration Release --no-restore

WORKDIR /src/src/LogAuth.Client.Sample
RUN dotnet publish "LogAuth.Client.Sample.csproj" --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Development
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LogAuth.Client.Sample.dll"]
