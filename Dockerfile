FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY . .
ARG SERVICE_PROJECT
RUN test -n "$SERVICE_PROJECT" && dotnet publish "$SERVICE_PROJECT" \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ARG SERVICE_ASSEMBLY
ENV SERVICE_ASSEMBLY=${SERVICE_ASSEMBLY}
ENTRYPOINT ["sh", "-c", "dotnet \"${SERVICE_ASSEMBLY}.dll\""]
