#!/bin/bash
set -e

/opt/activemq/bin/activemq console > /var/log/activemq.log 2>&1 &
for _ in $(seq 60); do
    (echo > /dev/tcp/127.0.0.1/61616) 2> /dev/null && break
    sleep 1
done
echo "ActiveMQ started"

start() {
    local name=$1 dll=$2 port=$3
    shift 3
    (cd "/app/$name" && env URL__base="http://0.0.0.0:$port" ASPNETCORE_URLS="http://0.0.0.0:$port" "$@" \
        dotnet "$dll" 2>&1 | sed -u "s/^/[$name] /") &
    echo "$name started on port $port"
}

start cache cache.dll 8007
start pricing pricing.dll 8002
start courier courier.dll 8006
start itinerary Itinerary.dll 8004
start tracking tracking.dll 8005
start order order.dll 8003
start quote quote.dll 8001
start core core.dll 8000
start fileserver FileServer.dll 8081
start gateway Gateway.dll 8080 Gateway__Routes__0__Url="$STEAT_URL"

echo "PS7 is running: open http://localhost:8080"
wait -n
echo "A server stopped, the container stops too"
exit 1
