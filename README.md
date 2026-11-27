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

### Frontend tracking (through the gateway)

Start ActiveMQ, PS7 (`py services.py start`), FileServer on 8081, then the COO Java HTTP
server (`mvn compile exec:java@server` in the Java repository).
Java's `DemoOrders.populate` initializes five demo orders in `OrderSaver`, with their PS7
delivery UUIDs. Then open `http://localhost:8080/pages/orders/`.
The demo reuses COO's original restaurants/dishes: Pasta Palace (R1), Burger Kung (R2),
and Falafel (R3), at the exact coordinates from `lyon.json`, with delivery point L1.
The frontend reads Alice's history from `/api/order/history/{userId}`. There are no frontend
order fixtures, generated mapping files or UUIDs to enter. Reloading creates no data.

Internet and configured Itinerary API keys are required to initialize the demo deliveries.
Alice is hardcoded, without authentication. At startup there is one order per display state.
Absolute timestamps are relative to startup time; Java simulates restaurant transitions and
courier movement every second, using the durations and geometry of the PS7 itinerary.
The frontend updates the countdown every second and reads states/positions every 5 seconds.
Preparation and failure are COO states: a failed courier stops at its failure position, since
PS7 has no failure state. Delivery completion is sent to PS7. The simulation stops with Java.
The frontend uses relative `/ps7/` URLs. The gateway routes `orders`, `tracking` and
`itinerary` to ports 8003, 8005 and 8004; other PS7 paths still go to Core on 8000.
Backend addresses are configured in `gateway/Gateway/Gateway/appsettings.json`; no CORS is required.

### Persistent JSON data

Order, Courier and Tracking save their data after each change in `data/deliveries.json`,
`data/couriers.json` and `data/tracking.json` at the repository root. These local files are
ignored by Git and are outside FileServer's public directory. Set `PS7_DATA_DIR` to use
another directory (an absolute path is recommended when starting multiple services).
Publishing the servers does not reset the data. Run only one instance of each service per data directory.
Writes replace the previous file atomically. Invalid JSON causes an error rather than silently resetting data.
Completed tracking entries still follow the existing cleanup retention policy.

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
