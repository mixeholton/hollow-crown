# The match server for private matches (docs/HOSTING.md). Build it from the repository's root:
#   docker build -f deploy/Dockerfile -t hollow-crown-server .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY sim/Directory.Build.props sim/
COPY sim/HollowCrown.Sim sim/HollowCrown.Sim
COPY sim/HollowCrown.Net sim/HollowCrown.Net
COPY sim/HollowCrown.Server sim/HollowCrown.Server
RUN dotnet publish sim/HollowCrown.Server -c Release -o /app -p:UseAppHost=false

# No shell and no root in it: the server is all there is to run.
FROM mcr.microsoft.com/dotnet/runtime:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
COPY content content
EXPOSE 7770/udp
# The answer comes from the loop that plays the matches: a server that hangs does not give it.
HEALTHCHECK --interval=30s --timeout=10s --start-period=20s --retries=3 CMD ["dotnet", "HollowCrown.Server.dll", "--probe", "7770"]
ENTRYPOINT ["dotnet", "HollowCrown.Server.dll", "--port", "7770"]
CMD ["--lobby", "20", "--reports", "/reports"]
