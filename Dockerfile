# The SDK builds the API and the four projects behind it; the ASP.NET runtime
# ships the result, so the image does not carry the compiler.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Volterp.Api/ Volterp.Api/
COPY Volterp.Application/ Volterp.Application/
COPY Volterp.Domain/ Volterp.Domain/
COPY Volterp.ElectronicInvoicing/ Volterp.ElectronicInvoicing/
COPY Volterp.Infrastructure/ Volterp.Infrastructure/

RUN dotnet restore Volterp.Api/Volterp.Api.csproj
RUN dotnet publish Volterp.Api/Volterp.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# The health check of the container asks the API from inside, and the runtime
# image does not carry curl.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

USER app

ENTRYPOINT ["dotnet", "Volterp.Api.dll"]
