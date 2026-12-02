# The StudySpot container image, built in three stages. Only the last one is the image:
# the first two have the build tools (Node.js, the .NET SDK), which the image doesn't need.
#   docker build -t studyspot-api .
#   docker compose up --build      (see compose.yaml)

# Stage 1: the React client, built by Node.js.
# --platform=$BUILDPLATFORM runs the build stages on the building machine's own CPU
# architecture, also when the image is for another one (an Apple Silicon Mac building for
# an amd64 server), so the compilers never run in a slow CPU emulator.
FROM --platform=$BUILDPLATFORM node:22-alpine AS client
WORKDIR /src/CoolApp.Client
# Only the package files first: this layer (and the slow `npm ci`) is reused from the
# cache until the dependencies change
COPY CoolApp.Client/package.json CoolApp.Client/package-lock.json ./
RUN npm ci
# Then the code: a code change rebuilds only from here on
COPY CoolApp.Client/ ./
RUN npm run build

# Stage 2: the API, built by the .NET SDK
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
# Set by the builder: amd64 or arm64, the architecture the image is built for
ARG TARGETARCH
WORKDIR /src
# The coding standard applies here too (analyzers, warnings as errors)
COPY Directory.Build.props .editorconfig ./
COPY CoolApp.Api/CoolApp.Api.csproj CoolApp.Api/
RUN dotnet restore CoolApp.Api -a $TARGETARCH
COPY CoolApp.Api/ CoolApp.Api/
# The client built in stage 1 goes where the publish step looks for it (CoolApp.Client/build)
COPY --from=client /src/CoolApp.Client/build CoolApp.Client/build/
RUN dotnet publish CoolApp.Api -a $TARGETARCH --no-restore -o /app -p:SkipClientBuild=true

# Stage 3: the image - only the ASP.NET runtime and the published application
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The SQLite file lives in /data, where compose mounts a volume, so the data survives a new
# container. The application doesn't run as root, so that user must be allowed to write there.
RUN mkdir /data && chown $APP_UID /data
# The image has a non-root user ready to use; ASP.NET listens on port 8080 in it
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "CoolApp.Api.dll"]
