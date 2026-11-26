# Delivery Service (PS7)

Green delivery service: couriers only walk or use JCDecaux bikes. Every server is a self-hosted C# CoreWCF service (.NET 8).

## What you need

- .NET 8 SDK
- Python 3 (for `services.py`)
- Java + ActiveMQ Classic (we use 5.19.11)
- An internet connection (Itinerary calls OpenRouteService and JCDecaux)

## Servers and ports

| Server    | Port  | What it does |
|-----------|-------|--------------|
| core      | 8000  | entry point for the client: asks for a quote, accepts it |
| quote     | 8001  | computes the quote (price, distance, delivery time), valid 10 min |
| pricing   | 8002  | computes the price from the route |
| order     | 8003  | delivery jobs (orders) and their status |
| itinerary | 8004  | route between two addresses (walk / bike) |
| tracking  | 8005  | live position of a delivery |
| courier   | 8006  | couriers (CRUD + available / unavailable) |
| cache     | 8007  | cache in front of JCDecaux and OpenRouteService (stations, geocoding, directions) |
| gateway   | 8080  | Intercepts every requests of PS7, and redirect them to the right server |
| ActiveMQ  | 61616 | events (new jobs, job accepted, positions), web console on 8161 |

## How to run everything

### 1. Publish the servers and gateway

`services.py` starts the programs from the `Releases` folder. This folder is not on Git, so everyone has to create it.
Do it the first time and after every `git pull` that changes the code (stop the servers first):

```powershell
dotnet publish servers/cache     -c Release -o Releases/cache
dotnet publish servers/pricing   -c Release -o Releases/pricing
dotnet publish servers/courier   -c Release -o Releases/courier
dotnet publish servers/Itenerary -c Release -o Releases/itinerary
dotnet publish servers/order     -c Release -o Releases/order
dotnet publish servers/quote     -c Release -o Releases/quote
dotnet publish servers/core      -c Release -o Releases/core
dotnet publish servers/tracking  -c Release -o Releases/tracking
dotnet publish gateway/Gateway/Gateway -c Release -o Releases/gateway
```

### 2. Start ActiveMQ (in its own terminal)

```powershell
cd <your activemq folder>\bin
.\activemq start
```

### 3. Start the servers

```powershell
py services.py start
```

To stop everything: `Ctrl+C`, or `py services.py stop` from another terminal.
`py services.py help` shows all the commands.
