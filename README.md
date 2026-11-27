# Delivery Service (PS7)

Green delivery service: couriers only walk or use JCDecaux bikes. Every server is a self-hosted C# CoreWCF service (.NET 8).

## What you need

- .NET 8 SDK
- Python 3 (for `services.py`)
- Node.js and npm (to build the frontend CSS)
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
| FileServer | 8081 | serves the frontend files |
| ActiveMQ  | 61616 | events (new jobs, job accepted, positions), web console on 8161 |

## How to run everything

### Frontend tracking (through the gateway)

Start ActiveMQ, then run `py services.py start` to launch the PS7 services, FileServer
and the gateway. Start the COO Java HTTP server with `mvn compile exec:java@server`
in the Java repository.
Select a user in Profile, then open `http://localhost:8080/pages/orders/` to view their order history from COO.
A new COO database contains five fixed past orders. At startup, the Order service adds
missing deliveries from its bundled `initial/deliveries.json` and keeps existing records.
Use a fresh COO data directory if you want to try the sample orders alongside an existing setup.
The map requests the route from PS7. Internet access and Itinerary API keys are required for route calculation.
The frontend uses relative `/ps7/` URLs. The gateway routes `orders`, `tracking` and
`itinerary` to ports 8003, 8005 and 8004; other PS7 paths still go to Core on 8000.
Backend addresses are configured in `gateway/Gateway/Gateway/appsettings.json`; no CORS is required.

### Accelerated delivery demo

Start the servers as described above and place an order with an available delivery slot.
After payment, the site opens the tracking page. For a delivery that is still waiting for
a courier, click **Simuler la livraison**. COO simulates two seconds of preparation, then
the PS7 demo courier sends its position every second along the route and completes the
delivery after five seconds.

### Persistent JSON data

Order, Courier and Tracking save their data after each change in `data/deliveries.json`,
`data/couriers.json` and `data/tracking.json` at the repository root. These local files are
ignored by Git and are outside FileServer's public directory. Set `PS7_DATA_DIR` to use
another directory (an absolute path is recommended when starting multiple services).
Publishing the servers does not reset the data. Run only one instance of each service per data directory.
Writes replace the previous file atomically. Invalid JSON causes an error rather than silently resetting data.
Completed tracking entries still follow the existing cleanup retention policy.
Order topics pending cleanup are saved with their delivery and retried after a restart or broker failure.

### 1. Publish the servers and gateway

`services.py` starts the programs from the `Releases` folder. This folder is not on Git, so everyone has to create it.
Do it the first time and after every `git pull` that changes the code (stop the servers first):

```powershell
npm install --prefix servers/FileServer/files
dotnet publish servers/cache     -c Release -o Releases/cache
dotnet publish servers/pricing   -c Release -o Releases/pricing
dotnet publish servers/courier   -c Release -o Releases/courier
dotnet publish servers/Itenerary -c Release -o Releases/itinerary
dotnet publish servers/order     -c Release -o Releases/order
dotnet publish servers/quote     -c Release -o Releases/quote
dotnet publish servers/core      -c Release -o Releases/core
dotnet publish servers/tracking  -c Release -o Releases/tracking
dotnet publish servers/FileServer -c Release -o Releases/fileserver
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
