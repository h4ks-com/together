# Build from the repository root so the shared protocol file is in reach:
#   docker build -f Relay/Dockerfile -t together-relay .
#   docker run -d --restart unless-stopped -p 7777:7777/udp -e TOGETHER_KEY=change-me together-relay
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Relay/ Relay/
COPY Game/Assets/Scripts/Net/RelayProtocol.cs Game/Assets/Scripts/Net/RelayProtocol.cs
RUN dotnet publish Relay/Together.Relay.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/runtime:8.0
WORKDIR /app
COPY --from=build /out .
EXPOSE 7777/udp
USER $APP_UID
ENTRYPOINT ["dotnet", "together-relay.dll"]
