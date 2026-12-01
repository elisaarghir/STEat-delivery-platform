FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
RUN apt-get update && apt-get install -y --no-install-recommends nodejs npm && rm -rf /var/lib/apt/lists/*
WORKDIR /src

COPY servers/FileServer/files/package*.json servers/FileServer/files/
RUN npm install --prefix servers/FileServer/files

COPY . .
RUN dotnet publish servers/cache/cache.csproj -c Release -o /out/cache \
 && dotnet publish servers/pricing/pricing.csproj -c Release -o /out/pricing \
 && dotnet publish servers/courier/courier.csproj -c Release -o /out/courier \
 && dotnet publish servers/Itenerary/Itinerary.csproj -c Release -o /out/itinerary \
 && dotnet publish servers/tracking/tracking.csproj -c Release -o /out/tracking \
 && dotnet publish servers/order/order.csproj -c Release -o /out/order \
 && dotnet publish servers/quote/quote.csproj -c Release -o /out/quote \
 && dotnet publish servers/core/core.csproj -c Release -o /out/core \
 && dotnet publish servers/FileServer/FileServer.csproj -c Release -o /out/fileserver \
 && dotnet publish gateway/Gateway/Gateway/Gateway.csproj -c Release -o /out/gateway

FROM mcr.microsoft.com/dotnet/aspnet:8.0
ARG ACTIVEMQ_VERSION=5.19.11
RUN apt-get update && apt-get install -y --no-install-recommends openjdk-17-jre-headless curl \
 && rm -rf /var/lib/apt/lists/* \
 && curl -fsSL https://archive.apache.org/dist/activemq/${ACTIVEMQ_VERSION}/apache-activemq-${ACTIVEMQ_VERSION}-bin.tar.gz \
    | tar -xz -C /opt \
 && mv /opt/apache-activemq-${ACTIVEMQ_VERSION} /opt/activemq

WORKDIR /app
COPY --from=build /out .
COPY docker/start.sh /app/start.sh
RUN sed -i 's/\r$//' /app/start.sh && chmod +x /app/start.sh

ENV PS7_DATA_DIR=/app/data \
    STEAT_URL=http://host.docker.internal:9001
VOLUME /app/data
EXPOSE 8080 8000 8001 8002 8003 8004 8005 8006 8007 8081 61616

CMD ["/app/start.sh"]
