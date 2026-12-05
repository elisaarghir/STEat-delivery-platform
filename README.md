# STEats Delivery Service (PS7) - Report

## Team C

- Théo HUYNH
- Bilel MAHDJOUB
- Elisa-Elena ARGHIR
- Ezedine BARATLI
- Amine BOUROUINA

## Contents

1. [How to run](#1-how-to-run)
2. [Tests, API documentation and demo](#2-tests-api-documentation-and-demo)
3. [Features](#3-features)
4. [Backend architecture](#4-backend-architecture)
5. [Frontend architecture](#5-frontend-architecture)

---

## 1. How to run

### Run everything with Docker

Docker is on the **`docker-image`** branch. It is not on the `main` branch because we did not have time to
approve the pull request before the deadline. See [Testing with Docker](#testing-with-docker).

### Run without Docker

#### Requirements

- .NET 8 SDK
- Python 3 (for `services.py`)
- Node.js and npm (FileServer builds the website's CSS from LESS files)
- Java 21 and Maven (for STEats)
- ActiveMQ Classic (we use version 5.19.11)
- An internet connection (to reach JCDecaux and OpenRouteService)

These ports must be free: 8000 to 8007 (PS7 servers), 8080 (Gateway), 8081 (FileServer), 9001 (STEats),
61616 (ActiveMQ).

#### 1. Clone the repositories

```powershell
git clone https://github.com/PNS-Conception/SI4-PS7-team_C.git
git clone https://github.com/PNS-Conception/coo-si4-26-27-coo-steats-group-9.git
cd SI4-PS7-team_C
```

The second repository is STEats (COO). The next commands run in the PS7 folder.

#### 2. Build the servers

Do this the first time, and after every `git pull` that changes the code. Stop the servers first.
`services.py` starts the programs from the `Releases` folder, which is not on Git.

```powershell
npm install --prefix servers/FileServer/files
dotnet publish servers/cache      -c Release -o Releases/cache
dotnet publish servers/pricing    -c Release -o Releases/pricing
dotnet publish servers/courier    -c Release -o Releases/courier
dotnet publish servers/Itenerary  -c Release -o Releases/itinerary
dotnet publish servers/order      -c Release -o Releases/order
dotnet publish servers/quote      -c Release -o Releases/quote
dotnet publish servers/core       -c Release -o Releases/core
dotnet publish servers/tracking   -c Release -o Releases/tracking
dotnet publish servers/FileServer -c Release -o Releases/fileserver
dotnet publish gateway/Gateway/Gateway -c Release -o Releases/gateway
```

#### 3. Start ActiveMQ (in its own terminal)

```powershell
cd <your activemq folder>\bin
.\activemq start
```

#### 4. Start the PS7 servers, the Gateway and FileServer

```powershell
py services.py start
```

The servers start one after the other, and their logs appear in the terminal. Press `Ctrl+C` to stop them all
(or run `py services.py stop` from another terminal). `py services.py help` lists the commands.

#### 5. Start STEats (in its own terminal, in the COO folder)

```powershell
mvn compile exec:java@server
```

STEats starts on port 9001. Then open **http://localhost:8080/** in a browser.

---

## 2. Tests, API documentation and demo

### Postman test suite

`PS7-scenarios.postman_collection.json`, at the root of the repository, contains **10 scenarios**. Each scenario
follows one of the flows and also checks the errors that can happen.

**How to run it:** start the servers (section 1), import the file into Postman, then click **Run collection**
(or **Run folder** for one scenario). The requests of a folder must run in order, because each request uses the
ids saved by the requests before it.

Each scenario creates its own quotes, jobs and couriers, and finishes them at the end. So the collection works
with any saved data, and you can run it again.

| Folder | What it checks |
|---|---|
| 1. Main flow | quote, accept, new job, courier details and accept, follow ID and positions, delivery, the courier is free again |
| 2. Failed delivery | a delivery that fails with a reason; the map tracking closes; no position is accepted after the end; a courier cannot be deleted while delivering |
| 3. Two couriers, one job | the second courier is refused (409) and nothing changes for him |
| 4. Quote rules | the requested time becomes the deadline; a quote is accepted only once; wrong requests are refused (400, 404, 409) |
| 5. Price rules | the price formula, the minimum price, the higher price when only one courier is free |
| 6. Several deliveries | other jobs at the same restaurant; two jobs that both arrive on time; the limit of 3 jobs; a courier too far away is refused |
| 7. Courier management | create, read, change and delete a courier; available or not; give and remove jobs |
| 8. Status rules | only the allowed status changes work; wrong reasons and unknown ids are refused |
| 9. Itinerary and cache | walk, or walk + bike + walk; the bike stations have bikes or free places; the second identical request is answered by the cache |
| 10. Demo delivery | the "Simulate delivery" button |

Not tested automatically: an expired quote (410) and an expired job (`NO_COURIER`), because they need 10 to
30 minutes of waiting.

### OpenAPI documentation

`openapi.json`, at the root of the repository, describes **all 34 routes** of the 8 PS7 servers: what each route
receives, what it returns, and its error codes. Each route says which server it belongs to and its address. Core
is described through the Gateway (`/ps7/...`), because the Gateway is the way the outside reaches it. The
ActiveMQ topics and messages are listed at the beginning of the file.

To read it: import it into Postman.

### Testing with Docker

The **`docker-image`** branch starts the whole system (PS7 and STEats) with one command. All the Docker files are
in its `docker/` folder:

| File | What it does |
|---|---|
| `docker/Dockerfile` | builds one image with the 8 PS7 servers, the Gateway, FileServer and ActiveMQ |
| `docker/start.sh` | inside the container, starts ActiveMQ, waits until it is ready, then starts every server |
| `docker/docker-compose.yml` | starts the PS7 image and a STEats image together |
| `docker/steat/` | a copy of the STEats code, so you do not need the COO repository |

You only need Git and Docker Desktop, started. You do not need the COO repository. Stop anything that uses the
ports listed in section 1, then:

```powershell
git clone https://github.com/PNS-Conception/SI4-PS7-team_C.git
cd SI4-PS7-team_C
git switch docker-image
cd docker
docker compose up --build
```

If you already cloned the repository, start from `git switch docker-image`.

Wait for the messages `PS7 is running: open http://localhost:8080` and `Steat server started on port 9001`, then
open **http://localhost:8080/**. The Postman collection works with Docker too (same ports).
To stop: `Ctrl+C`, then `docker compose down`. `docker compose down -v` also deletes the saved data.

### Demo flow

1. **Profile**: log in as *Alice*.
2. **Home**: choose a restaurant. Each card shows the delivery time computed by PS7. Click **View Menu** and add
   dishes.
3. **Checkout**: confirm, choose a delivery point (the delivery price comes from a PS7 quote), choose a time,
   validate, then pay. STEats then asks PS7 for the delivery: a quote is accepted and a job is created.
4. **Tracking** (it opens after the payment): the job waits for a courier. Slide **Simulate delivery**: a demo
   courier accepts the job, moves along the real route on the map, and delivers.
5. **Orders**: the order goes from "Waiting for a courier" to "A courier accepted" to "Delivered".

To play the courier yourself, use folders 1, 2 and 6 of the Postman collection.

---

## 3. Features

All the mandatory flows of the subject work.

| Feature | How it works |
|---|---|
| **Flow 1: a delivery is requested** | `POST /delivery/request` on Core returns a quote: an id, a price, a distance and an estimated delivery time, valid 10 minutes. The price depends on the distance (on foot or by bike), the number of items and the number of free couriers. For urgency, the customer can ask for a delivery time. |
| **Flow 2: a quote is accepted** | `POST /quotes/{id}/accept` on Core accepts the quote (only once) and creates a job with an id, a distance and a price. Order sends `NEW_JOB` on the `delivery.jobs` topic. The answer comes back at once; the customer follows the job afterwards, so no request stays open while waiting for a courier. |
| **Flow 3: a courier asks for the details of a job** | `GET /orders/{id}/details` returns the route to the restaurant and the route to the customer (on foot or by JCDecaux bike), when to pick up the food, the other jobs waiting at the same restaurant, and whether the courier can take the job. A courier who is already delivering can take a new job only if all his deliveries, old and new, still arrive on time. |
| **Flow 4: a courier accepts a job** | `POST /orders/{id}/accept` gives the job to the courier. Tracking creates the follow ID and its topic. Order sends `JOB_ACCEPTED` to the customer and `JOB_TAKEN` to the other couriers. |
| **Flow 5: a courier sends his position** | `POST /tracking/{followId}/position/update` saves the position and sends it on the `tracking.{followId}` topic. |
| **Flow 6: cleanup after the delivery** | `deliver` or `fail` closes the tracking and makes the courier free again at once. The topics and the tracking data are deleted 10 minutes later. The job itself is kept, as history. |
| **Cache** | Every request to JCDecaux and OpenRouteService goes through the Cache server, which keeps each kind of answer for a set time. |
| **Messages (ActiveMQ)** | Topics for new jobs, job status and courier positions. |
| **Website: follow the delivery** | After the payment, the tracking page shows the status, the expected arrival time and a map with the route, the restaurant, the customer and the courier. |

### Limits

- STEats reads the job status and starts the demo directly on Order (`GET /orders/{id}`,
  `POST /orders/{id}/demo`). These calls should go through Core (`GET /deliveries/{id}/get`,
  `POST /deliveries/{id}/demo`), which already has them, but we did not have time to change STEats.
- STEats asks PS7 for the status of each delivery every 5 seconds, because we could not use any framework in the
  COO project. WebSockets could be used for this part instead.
- When a courier has several jobs, we consider that he already picked up the food of his current jobs, and he
  delivers them in the order of their deadlines, not along the shortest route.

---

## 4. Backend architecture

### Choices for the whole system

| Choice | Why |
|---|---|
| **One server for each task, and each server keeps its own data** (C#, self-hosted, CoreWCF) | we can change or restart one server without touching the others |
| **REST with JSON** for every request that needs an answer | it is simple, and any program can call it (STEats, the browser, Postman) |
| **ActiveMQ topics** to announce events | the sender does not need to know who listens; there is one topic per job and per delivery, so a customer only receives the messages about his own delivery |
| **`GET` routes to read the current state** | a message can be missed, but the state can always be read again |
| **Save first, then send the message**; a failed send never stops the request | if ActiveMQ is down, the request still works and the saved data stays correct |
| **If one step fails, the steps before it are undone** (for example, Tracking is down when a courier accepts) | the courier is freed and the job goes back to `PENDING`, so nothing stays half done |
| **A new service object for each request, and the data in one shared place protected by a lock** | two requests at the same time cannot change the same data at once |
| **One JSON file per server** (`data/*.json`, or the folder given in `PS7_DATA_DIR`) | jobs, couriers and positions are kept when a server restarts |
| **Clear HTTP error codes**: 400 wrong input, 404 unknown id, 409 not allowed in the current status, 410 expired quote, 502 another server or an external API does not answer | the caller knows what went wrong |

### Core (8000): the entry point

- **What it does:** it is the single entry point for STEats and the website: ask for a quote, accept it, read a
  delivery, start the demo.
- **Why a separate server:** outside programs only need to know Core. We can change the other servers without
  changing them.
- **Who talks to it, and how:** STEats and the website, with HTTP through the Gateway (`/ps7/...`).
  Routes: `POST /delivery/request`, `POST /quotes/{id}/accept`, `GET /deliveries/{id}/get`,
  `POST /deliveries/{id}/demo?readyAt=`. Core calls Quote (create and accept a quote) and Order (create, read and
  demo a job). To accept, Core first accepts the quote in Quote, then creates the job in Order with the data of
  that quote. So the customer cannot change the price, and one quote gives at most one job. Errors from the other
  servers keep their code; if Order does not answer, Core returns 502.
- **Data:** none.

### Quote (8001): quotes

- **What it does:** creates a quote with an id, a price, a distance and an estimated delivery time (Flow 1).
- **Why a separate server:** a quote has its own rules (valid 10 minutes, accepted only once) and needs three
  other servers to be built.
- **Who talks to it, and how:** Core, with `POST /quotes`, `GET /quotes/{id}`, `POST /quotes/{id}/accept`. Quote
  calls Itinerary (route from the restaurant to the customer), Courier (`GET /couriers?available=true`) and
  Pricing. Estimated time = preparation time + travel time. If the customer asks for a time that is too early,
  the answer is 409 with the earliest possible time. If Courier does not answer, Quote counts one free courier,
  so the customer still gets a price.
- **Data:** in memory. A quote is valid 10 minutes (410 after that) and can be accepted only once (409 the second
  time). Expired quotes are deleted each time a new quote is created.

### Pricing (8002): the price

- **What it does:** computes the delivery price.
- **Why a separate server:** the price rules can change on their own. The server only computes, keeps no data,
  and is easy to test.
- **Who talks to it, and how:** Quote, with `POST /pricing/calculate`, sending the parts of the route, the number of
  items and the number of free couriers.
- **Data:** none. The prices are in `servers/pricing/appsettings.json`.

```
price = max(2.00, 1.00 + 0.70 × km on foot + 0.50 × km by bike + 0.15 × (items − 1))
        × 1.20 when only one courier is free
```

Walking costs more per km because the courier needs more time. Each extra item adds something to carry. When only
one courier is free, he is in high demand. A very short delivery still costs at least 2.00 €. Prices use the
`decimal` type, which has no rounding errors.

### Order (8003): jobs

- **What it does:** keeps the jobs and their status: `PENDING` (waiting for a courier), then `ACCEPTED`, then
  `DELIVERED` or `FAILED` (Flows 2, 3, 4 and 6).
- **Why a separate server:** the job is the center of a delivery. One server decides its status and asks the other
  servers for what it needs.
- **Who talks to it, and how:**
  - Core calls `POST /orders`, `GET /orders/{id}` and the demo route;
  - the courier application calls, through the Gateway, `GET /orders?status=PENDING`, `GET /orders/{id}/details`,
    `POST /orders/{id}/accept`, `POST /orders/{id}/deliver` and `POST /orders/{id}/fail`;
  - STEats calls `GET /orders/{id}`;
  - Order calls Courier (give and remove a job), Tracking (start and close the tracking) and Itinerary (routes);
  - Order sends messages on `delivery.jobs` (`NEW_JOB`, `JOB_TAKEN`, `JOB_EXPIRED`) and on `order.{id}`
    (`JOB_ACCEPTED`, `DELIVERED`, `FAILED`).
- **How it works:**
  - before changing a status, Order checks, inside a lock, that the job still has the expected status. So if two
    couriers accept the same job, the second one gets 409;
  - for the details, Order computes the courier's whole trip: his current jobs and the new one, in the order of
    their deadlines, with real routes. If one delivery would be late, the answer says which one and by how many
    minutes. A courier can have at most 3 jobs (`Jobs:MaxOrdersPerCourier`). When the courier accepts, Order does
    the same check again;
  - to accept: give the job to the courier, change the status to `ACCEPTED`, start the tracking. If one step fails,
    the steps before it are undone;
  - every 30 seconds, a job still `PENDING` 30 minutes after its deadline becomes `FAILED` (`NO_COURIER`);
  - every 60 seconds, the `order.{id}` topics of jobs finished more than 10 minutes ago are deleted. If ActiveMQ is
    down or Order restarts, it tries again later;
  - the demo courier (`POST /orders/{id}/demo`) uses the same code as a real courier.
- **Data:** `data/deliveries.json`, saved after every change (the file is written first, then the data in memory
  is updated). `servers/order/initial/deliveries.json` gives example deliveries at the first start.

### Itinerary (8004): the fastest route

- **What it does:** finds the fastest route for a courier: on foot, or on foot + JCDecaux bike + on foot.
- **Why a separate server:** three parts need routes: Quote (price and time), Order (details and demo) and the
  website (map).
- **Who talks to it, and how:** Quote, Order and the website, with `POST /itinerary/itinerary`. It receives a start
  (an address, or the GPS position of a courier) and a destination. It only calls Cache (`geocode`, `stations`,
  `directions`).
- **How it works:**
  1. It turns the addresses into GPS coordinates, both at the same time (not needed if coordinates are given).
  2. It gets the JCDecaux stations of the city. The city is matched to a JCDecaux contract, for example
     `Caluire-et-Cuire → lyon`.
  3. It picks the start station (the closest open one with a bike) and the end station (the closest open one with
     a free place to leave the bike). It measures the straight-line distance itself with the Haversine formula, so
     choosing among hundreds of stations costs no request to an external API.
  4. It asks for the three real routes (walk, bike, walk) and for the route on foot only, then returns the faster
     one, because the deadline is a time, not a distance. If no good pair of stations exists, the courier walks.
- **Data:** none.

### Tracking (8005): the courier's position

- **What it does:** keeps the position and the status of one delivery, found by its follow ID (Flows 4, 5 and 6).
- **Why a separate server:** positions change very often. Keeping them out of Order keeps Order simple. With the
  follow ID, a customer can follow a delivery without having access to the job.
- **Who talks to it, and how:** Order creates and closes the tracking (`POST /tracking`,
  `POST /tracking/{followId}/complete`); the courier application sends positions
  (`POST /tracking/{followId}/position/update`); the website reads them (`GET /tracking/{followId}`). Every change
  is sent on the `tracking.{followId}` topic.
- **Rules:** wrong coordinates give 400. Once the delivery is finished (`COMPLETED`), new positions are refused
  (409). Only the last position is kept. The data and the topic are deleted 10 minutes after the end.
- **Data:** `data/tracking.json`.

### Courier (8006): couriers

- **What it does:** keeps the couriers, whether they are available, and the jobs they are doing.
- **Why a separate server:** only one server owns the courier data. Order asks it instead of keeping a copy.
- **Who talks to it, and how:** the courier application (`POST`, `GET`, `PUT`, `DELETE /couriers`,
  `POST /couriers/{id}/availability`), Order (`POST /couriers/{id}/orders/assign` and `release`) and Quote
  (`GET /couriers?available=true`).
- **Rules:** a new courier is not available. A job can only be given to an available courier (409 otherwise). A
  courier cannot be deleted while he is delivering (409).
- **Data:** `data/couriers.json`.

### Cache (8007): JCDecaux and OpenRouteService

- **What it does:** answers the repeated requests to JCDecaux and OpenRouteService.
- **Why a separate server:** the API keys and the request limits are in one place, and every server that needs
  this data shares the same saved answers.
- **Who talks to it, and how:** Itinerary, with `GET /stations?contract=`, `GET /geocode?text=` and
  `POST /directions`. There are also `GET /stats` (how many answers came from the cache) and `DELETE /cache`. Only
  Cache calls JCDecaux and OpenRouteService, and only when it does not have the answer yet.
- **How long each answer is kept** (`servers/cache/appsettings.json`; 0 turns it off):

| Data | Kept for | Why |
|---|---|---|
| JCDecaux stations | 60 seconds | the number of bikes and free places changes often |
| address → GPS coordinates | 24 hours | an address does not move |
| route between two points | 30 minutes | roads rarely change, but there can be works |

- **How it works:** two threads, as asked in the subject. The request threads read the saved answers, and a
  background thread deletes the expired ones every 60 seconds (an expired answer is never used, even before it is
  deleted). GPS coordinates are rounded to 4 decimals (about 10 m), so two points very close to each other share
  the same saved route. If several requests ask for the same missing answer at the same time, only one request is
  sent to the API and the others wait for its result. A failed request is not saved, and the answer is 502.
- **Data:** in memory.

### Gateway (8080) and FileServer (8081)

- **Gateway – what it does:** gives one address to the browser and to the other programs, and sends each request to
  the right server.
- **Gateway – why:** the website and the APIs have the same address, so the browser does not block the requests
  (no CORS problem), and the website does not need to know the ports.
- **Gateway – how:** one CoreWCF operation accepts any request and chooses the server from the start of the path,
  as set in `gateway/Gateway/Gateway/appsettings.json` (the longest matching start wins):
  `/api/` → STEats; `/ps7/orders`, `/ps7/couriers`, `/ps7/tracking`, `/ps7/itinerary` → that server; any other
  `/ps7/` → Core (`/ps7` is removed from the path); anything else → FileServer. The method, the headers and the body
  are copied, and the answer is sent back unchanged. If a server does not answer, the Gateway returns 502. Quote,
  Pricing and Cache have no route here, because only the other PS7 servers use them.
- **FileServer – what it does:** sends the website files (HTML, CSS, JavaScript). It is a self-hosted C# server.

### Link with STEats (COO)

When a customer pays, STEats asks Core for a quote and accepts it, which creates the job. Then STEats asks Order for
the job status every 5 seconds (`GET /orders/{id}`). When the job is `DELIVERED` or `FAILED`, STEats updates the
order and its monitoring of delays and failures. The "Simulate delivery" button goes from STEats to the demo route
of Order. See [Limits](#limits) about these two calls.

---

## 5. Frontend architecture

The website is in `servers/FileServer/files`. It is written in HTML, CSS and JavaScript, with web components. It
is sent by FileServer, through the Gateway.

### Files

- `src/styles.less`: the styles shared by all pages, turned into `dist/styles.css`.
- `dist/`: the files sent by FileServer.
  - `index.html`, `script.js`, `styles.css`: the home page and the shared styles.
  - `pages/`: one folder per page (`menu`, `checkout`, `orders`, `tracking`, `profil`, `admin`), each with its
    HTML, CSS and JavaScript.
  - `components/`: one folder per web component, each with its JavaScript and CSS.
  - `helpers/`: shared JavaScript files that do not display anything.

**Why we split the files this way:** everything one page needs is in its own folder, so we can change a page without
touching the others. A component is used by several pages, so it has its own folder. Code used by several pages is
written once, in `helpers/`. The home page is at the root because it is the first page, served at `/`.

### Pages

| Page | Folder | What it does |
|---|---|---|
| Home | `dist/` (root) | lists the restaurants, with filters (type of food, highest price, name); each card shows the delivery time computed by PS7 |
| Menu | `pages/menu` | dishes, cart, suggested dishes |
| Checkout | `pages/checkout` | delivery point, delivery price (PS7 quote), time, validation, payment |
| Orders | `pages/orders` | current and past orders; the stage comes from PS7 (waiting for a courier, courier accepted, delivered), and a message appears when a courier accepts |
| Tracking | `pages/tracking` | stages of the delivery, expected arrival time, and a map (Leaflet) with the route, the restaurant, the customer and the courier; "Simulate delivery" for the demo |
| Profile | `pages/profil` | choose the user |
| Admin | `pages/admin` | failure rate and alerts (COO) |

### Components

Each component is in `dist/components/<name>/`, with its JavaScript and CSS.

| Component | Used in | What it shows |
|---|---|---|
| `header` | every page | the navigation bar |
| `restaurant-card` | Home | one restaurant; it updates itself when its delivery time arrives |
| `dish-card-menu`, `dish-card` | Menu, Checkout | one dish and its quantity |
| `cart-card` | Menu, Checkout | the cart, saved in the browser |
| `suggestions-card` | Menu | the suggested dishes |
| `checkout-card` | Checkout | the steps of the order: delivery point, price, time, validation, payment |
| `order-card` | Orders | one order and its stage |
| `order-tracking` | Tracking | the stages, the delivery information and the map |

**Why web components:** each part can be reused, and its style stays inside it, so it cannot change the look of a
page or of another component (shadow DOM). A component receives its data through HTML attributes and reports what
the user does through events, so components do not depend on each other.

### Helpers

| File | What it does |
|---|---|
| `api-url.js` | the address of the Gateway, written in one place for every page |
| `ps7-api.js` | all the calls to PS7: quote, job, tracking, route |
| `orders-api.js` | the order history, and the stage of a delivery (from the STEats status and the PS7 status) |
| `suggestions-api.js` | the suggested dishes |
| `notice.js` | the message shown when a courier accepts |
| `duration.js` | shows durations in hours and minutes |
| `discount-visuals.js` / `.css` | shows the discount of a restaurant |
