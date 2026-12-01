FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props BenefitCard.slnx ./
COPY src/BenefitCard.Domain/BenefitCard.Domain.csproj src/BenefitCard.Domain/
COPY src/BenefitCard.Contracts/BenefitCard.Contracts.csproj src/BenefitCard.Contracts/
COPY src/BenefitCard.Application/BenefitCard.Application.csproj src/BenefitCard.Application/
COPY src/BenefitCard.Infrastructure/BenefitCard.Infrastructure.csproj src/BenefitCard.Infrastructure/
COPY src/BenefitCard.Api/BenefitCard.Api.csproj src/BenefitCard.Api/
RUN dotnet restore src/BenefitCard.Api/BenefitCard.Api.csproj
COPY src/ src/
RUN dotnet publish src/BenefitCard.Api/BenefitCard.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# fontconfig: required by QuestPDF (Skia) for PDF rendering; curl: container health checks.
RUN apt-get update \
 && apt-get install -y --no-install-recommends libfontconfig1 curl \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_gcServer=1
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 CMD curl -fsS http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "BenefitCard.Api.dll"]
