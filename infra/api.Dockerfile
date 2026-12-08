FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source/backend
COPY backend/ ./
COPY contracts/openapi/ /source/contracts/openapi/
RUN dotnet restore src/Daqeeqa.Api/Daqeeqa.Api.csproj
RUN dotnet publish src/Daqeeqa.Api/Daqeeqa.Api.csproj --no-restore -c Release -o /out /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Daqeeqa.Api.dll"]
