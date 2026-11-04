# Exercise 3, the Dockerfile way. (The SDK way, with no Dockerfile, is in the README.)
# Build from the "solutions" folder, because the host references Lessons 10 and 22:
#   docker build -f 25-cloud-native/Dockerfile -t contoso/ordering-api:dev .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Shared build settings first, so the restore layer is cached until they change.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY 10-projects/Contoso.SharedKernel/ 10-projects/Contoso.SharedKernel/
COPY 22-architecture/src/ 22-architecture/src/
COPY 25-cloud-native/Contoso.ServiceDefaults/ 25-cloud-native/Contoso.ServiceDefaults/
COPY 25-cloud-native/Contoso.Ordering.Host/ 25-cloud-native/Contoso.Ordering.Host/

RUN dotnet restore 25-cloud-native/Contoso.Ordering.Host/Contoso.Ordering.Host.csproj
RUN dotnet publish 25-cloud-native/Contoso.Ordering.Host/Contoso.Ordering.Host.csproj -c Release -o /app --no-restore

# Chiseled: a minimal Ubuntu image with no shell or package manager. Runs as a non-root user.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS final
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
ENTRYPOINT ["dotnet", "Contoso.Ordering.Host.dll"]
