# Build from the repository root:
#   docker build -f distribution/multilang/Dockerfile -t sonarr-multilang .
FROM node:24.19.0-alpine AS ui
WORKDIR /src
COPY package.json yarn.lock ./
RUN yarn install --frozen-lockfile --network-timeout 600000
COPY . .
RUN yarn build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
ARG SONARR_VERSION=5.0.0.9416
ARG BRANCH=language-slots
WORKDIR /src
COPY . .
# Same steps as .github/actions/build/action.yml (Update Version Number + Build Backend + Package for linux)
RUN sed -i -e "s/<AssemblyVersion>[0-9.*]\+<\/AssemblyVersion>/<AssemblyVersion>${SONARR_VERSION}<\/AssemblyVersion>/g" \
           -e "s/<AssemblyConfiguration>[\$()A-Za-z-]\+<\/AssemblyConfiguration>/<AssemblyConfiguration>${BRANCH}<\/AssemblyConfiguration>/g" src/Directory.Build.props && \
    dotnet msbuild -restore src/Sonarr.sln -p:SelfContained=true -p:Configuration=Release -p:Platform=Posix \
        -p:RuntimeIdentifiers=linux-musl-x64 -p:EnableWindowsTargeting=true -p:NuGetAudit=false -t:PublishAllRids && \
    folder=/out/Sonarr && mkdir -p $folder && \
    cp -r _output/net10.0/linux-musl-x64/publish/* $folder && \
    cp -r _output/Sonarr.Update/net10.0/linux-musl-x64/publish $folder/Sonarr.Update && \
    cp LICENSE.md $folder && \
    rm -f $folder/ServiceUninstall.* $folder/ServiceInstall.* $folder/Sonarr.Windows.* && \
    cp $folder/Sonarr.Mono.* $folder/Openur.Mono.Unix.* $folder/libMono.Unix.* $folder/Sonarr.Update/
COPY --from=ui /src/_output/UI /out/Sonarr/UI
RUN find /out/Sonarr -name ffprobe -o -name Sonarr -o -name Sonarr.Update | xargs -r chmod a+x

FROM ghcr.io/linuxserver/baseimage-alpine:3.22
ARG PACKAGE_VERSION=local
LABEL org.opencontainers.image.source="https://github.com/doommius/Sonarr" \
      org.opencontainers.image.description="Sonarr with multiple wanted languages per series" \
      org.opencontainers.image.licenses="GPL-3.0"
ENV XDG_CONFIG_HOME="/config/xdg" \
    COMPlus_EnableDiagnostics=0 \
    TMPDIR=/run/sonarr-temp \
    PUID=99 PGID=100
RUN apk add --no-cache icu-libs sqlite-libs xmlstarlet && \
    mkdir -p /app/sonarr && \
    printf 'UpdateMethod=docker\nBranch=language-slots\nPackageVersion=%s\nPackageAuthor=[doommius](https://github.com/doommius/Sonarr)\n' "$PACKAGE_VERSION" > /app/sonarr/package_info
COPY --from=backend /out/Sonarr /app/sonarr/bin
COPY distribution/multilang/root/ /
EXPOSE 8989
VOLUME /config
