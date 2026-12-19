FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src

COPY Directory.Build.props ./
COPY fin-api.sln ./
COPY Src/ ./Src/

RUN dotnet restore Src/Fin.API/Fin.API.csproj
RUN dotnet publish Src/Fin.API/Fin.API.csproj -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=api-build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

# Executa como usuário não-root nativo das imagens oficiais .NET
USER $APP_UID

ENTRYPOINT ["dotnet", "Fin.API.dll"]
