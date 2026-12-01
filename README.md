# Delivery Service (PS7) - Report

## Team

- Théo HUYNH
- Bilel MAHDJOUB
- Elisa-Elena ARGHIR
- Ezedine BARATLI
- Amine BOUROUINA

## Contents

**Backend**

1. [Architecture](#1-architecture)
   - [Services](#services)
   - [Communication mechanisms (design choices)](#communication-mechanisms-design-choices)
2. [Delivery persons](#2-delivery-persons)
3. [Quotes](#3-quotes)
   - [Price](#price)
4. [Delivery jobs and tracking](#4-delivery-jobs-and-tracking)
   - [Cleanup once a delivery is done](#cleanup-once-a-delivery-is-done)
5. [GPS and itineraries](#5-gps-and-itineraries)
6. [Multiple deliveries](#6-multiple-deliveries)
7. [Cache](#7-cache)
8. [Persistence and exceptional cases](#8-persistence-and-exceptional-cases)

**Frontend**

9. [Front end](#9-front-end)
   - [Pages](#pages)
   - [File architecture](#file-architecture)
   - [Components](#components)
   - [Design choices](#design-choices)

[Running locally](#running-locally)

---

# Backend

## 1. Architecture

### Services

| Service | Port | Responsibility |
|---------|------|----------------|
| Core | 8000 | single entry point for clients: ask for a quote, accept it, follow a delivery |
| Quote | 8001 | builds an identifiable quote (price, distance, estimated time) valid 10 min |
| Pricing | 8002 | computes the price from the route, the items and the couriers available |
| Order | 8003 | delivery jobs: creation, details, acceptance, delivered / failed, expiry |
| Itinerary | 8004 | fastest route between two points (walk, JCDecaux bike, walk) |
| Tracking | 8005 | live position and status of a delivery (Delivery Follow ID) |
| Courier | 8006 | delivery persons: CRUD, availability, jobs in progress |
| Cache | 8007 | cache in front of JCDecaux and OpenRouteService |
| Gateway | 8080 | one address for the front end: routes `/api/` to COO and `/ps7/...` to the right PS7 server |
| FileServer | 8081 | serves the front end |
| ActiveMQ | 61616 | events (new jobs, job accepted / taken, delivered, positions) |

### Communication mechanisms (design choices)

- **REST (CoreWCF WebHttp, JSON) for every request that needs an answer** (quote, accept, details, CRUD,
  position update) - it is simple, synchronous and easy to call from any client.
- **ActiveMQ topic `delivery.jobs` (`NEW_JOB`, `JOB_TAKEN`) to tell delivery persons that a job exists or is
  taken** - with publish / subscribe, Order does not need to know who is listening.
- **ActiveMQ topic `order.{id}` (`JOB_ACCEPTED`, `DELIVERED`, `FAILED`, `JOB_EXPIRED`) to tell the client what
  happens to its job** - the client does not keep a request open while waiting for a courier.
- **ActiveMQ topic `tracking.{followId}` for the live position** - one topic per delivery, deleted when the
  delivery is over.
- **REST `GET` on Core, Order and Tracking to read the current state** - events can be missed, the state can
  always be read again.

---

## 2. Delivery persons

- **CRUD** - Courier: `POST /couriers`, `GET /couriers/{id}`, `GET /couriers?available=`, `PUT /couriers/{id}`,
  `DELETE /couriers/{id}` (refused while the courier is delivering).
- **Available / unavailable** - `POST /couriers/{id}/availability` with `{ "available": true }`.
- **See the delivery jobs** - subscribe to `delivery.jobs`, or `GET /orders?status=PENDING`.
- **Request the details** - `GET /orders/{id}/details?courierId=&lat=&long=`: route to the restaurant, route to
  the client, pickup time, other jobs at the same restaurant, and `canAccept` with the reason.
- **Accept** - `POST /orders/{id}/accept`.
- **Update the position** - `POST /tracking/{followId}/position/update`.

---

## 3. Quotes

- **The request contains** the items (name, quantity), the pickup address, the delivery address (address
  and / or GPS coordinates), the preparation time and an optional requested delivery time
  (Core `POST /delivery/request`).
- **The answer contains** a quote ID, the price, the distance, the estimated delivery time and a validity
  of 10 min.
- **An accepted quote becomes a delivery job** (`POST /quotes/{id}/accept`) - an expired quote gives 410,
  a quote accepted twice gives 409.

### Price

The price is computed by Pricing (values in `appsettings.json`):

```
price = max(2.00, 1.00 + 0.70 x walk km + 0.50 x bike km + 0.15 x (items - 1))
        x 1.20 when only one delivery person is available
```

- **Distance: walking costs more per km than biking** - walking is slower, so the courier is busy longer.
- **Items: +0.15 € per extra item** - there is more to carry.
- **Availability: x1.20 when only one courier is left** - the last courier is a scarce resource.
- **Minimum price of 2.00 €** - a very short delivery still costs a trip.

---

## 4. Delivery jobs and tracking

- **Every subscriber of `delivery.jobs` is notified** - each courier then asks for the details with his own
  position, and only those who can deliver on time can accept.
- **Core answers immediately with the job (`PENDING`)** - the client follows `order.{id}` or reads the job again
  (`GET /deliveries/{id}/get`), so no request stays open while waiting for a courier.
- **A job cannot be accepted twice** - the change `PENDING -> ACCEPTED` is done under a lock in Order, the second
  courier gets 409, and `JOB_TAKEN` is published so the others remove the job.
- **A job still `PENDING` 30 min after its deadline becomes `FAILED` (`NO_COURIER`)** - the client is not left
  waiting forever.
- **The Delivery Follow ID is created by Tracking when the job is accepted** - it is returned in the job and in
  `JOB_ACCEPTED`.
- **The state can be read at any moment** - `GET /tracking/{followId}` (last position, status) and
  `GET /orders/{id}` work even if events were missed.
- **Positions are sent by the courier app** - the demo courier sends one position per second.
- **A delivery ends with `deliver` or `fail`** (`CLIENT_NOT_FOUND`, `DELIVERY_POINT_UNREACHABLE`).

### Cleanup once a delivery is done

- **The courier is released immediately** - he can take other jobs.
- **The tracking is closed immediately (`COMPLETED`)** - no more positions are accepted.
- **The topics `order.{id}` and `tracking.{followId}` and the tracking entry are deleted after 10 min**
  (checked every 60 s, retried after a broker failure or a restart) - the client still has time to read the
  last events.
- **Expired quotes are removed on every new quote, expired cache entries every 60 s** - memory does not grow.
- **The job itself is kept** (final status, times, failure reason) - it is the delivery history.

---

## 5. GPS and itineraries

- **A delivery person can walk or take a JCDecaux bike** - with a bike, the trip has three parts: walk to a
  station that has a bike, ride to a station that has a free place to leave it, then walk to the destination.
- **We use the real JCDecaux stations** - with their position, whether they are open, and how many bikes and
  free places they have right now.
- **We first pick the two stations ourselves with a simple distance calculation (Haversine)** - the closest
  station with a bike to the start and the closest one with a free place to the end; only then do we ask
  OpenRouteService for the real routes, so we use few requests.
- **We also ask for the route on foot only, and keep the faster of the two** - the goal is the fastest route,
  not the shortest. If no good pair of stations is found, the delivery person simply walks.

---

## 6. Multiple deliveries

- **A courier can accept a job while already delivering** - before `canAccept`, Order simulates the whole trip:
  first the restaurant of the new job (waiting for the pickup time if he is early), then every customer,
  current and new, ordered by deadline, with real routes.
- **If any delivery would be late, the job is refused with the reason** (`Order '...' would be 7 min late.`) -
  a new job never makes another delivery late.
- **A courier has at most 3 jobs at a time** (`Jobs:MaxOrdersPerCourier`) - a courier on foot or on a bike can only carry
  a few orders.
- **The stops are ordered by deadline** - it is simple and safe.

---

## 7. Cache

- **The Cache server sits between Itinerary and the external APIs** - every service gets the same cached data.
- **Keys use coordinates rounded to 4 decimals (about 10 m)** - nearby requests share the same entry.
- **JCDecaux stations: 60 s** - the number of bikes and free places changes often.
- **Geocoding (address -> coordinates): 24 h** - an address does not move.
- **Directions (route between two points): 30 min** - roads do not change, but we refresh in case of works.
- **The durations are in `servers/cache/appsettings.json`** - 0 disables a cache.

---

## 8. Persistence and exceptional cases

- **Order, Courier and Tracking save their data after each change (`data/*.json`)** - a restart keeps jobs,
  couriers and positions.
- **Errors have clear codes** - an unreachable service answers 502 with a message, invalid input 400, an
  invalid state 409.
- **A failure during acceptance is rolled back** - the courier is released and the job goes back to `PENDING`.

---

# Frontend

## 9. Front end

### Pages

- **Home** - the user sees the restaurants and filters them by cuisine, max price and name.
- **Menu** - the user adds dishes to the cart and gets AI recommendations.
- **Checkout** - the user chooses a delivery point, sees the price including delivery (PS7 quote), chooses a
  time, validates, then pays.
- **Orders** - the user sees the orders in progress and the history; the stages follow PS7 (waiting for a
  courier, courier accepted, delivered) and a warning appears when a courier accepts.
- **Tracking** - timeline, estimated arrival and a live map (Leaflet) with the route, the restaurant, the client
  and the courier; a "Simulate delivery" button for the demo.
- **Profile** - the user is chosen here.
- **Admin** - failure rate and alerts (A3*).

### File architecture

The front end is in `servers/FileServer/files`:

- `src/styles.less`: the global styles, compiled to `dist/styles.css`
- `dist/`: the files served by FileServer
  - `index.html`, `script.js`, `styles.css`: the home page and the global styles
  - `pages/`: one folder per page (`menu`, `checkout`, `orders`, `tracking`, `profil`, `admin`), each with its HTML, CSS and JS
  - `components/`: one folder per web component (`header`, `restaurant-card`, `dish-card`, `dish-card-menu`, `cart-card`, `suggestions-card`, `checkout-card`, `order-card`, `order-tracking`), each with its JS and CSS
  - `helpers/`: shared scripts without display (`orders-api.js`, `ps7-api.js`, `suggestions-api.js`, `notice.js`)

### Components

- `header`: the navigation bar, on every page
- `restaurant-card`: one restaurant in the list of the home page
- `dish-card-menu`: the list of dishes of a restaurant, in Menu
- `dish-card`: one dish, in Menu and Checkout
- `cart-card`: the cart, in Menu and Checkout
- `suggestions-card`: the AI recommendations, in Menu
- `checkout-card`: the order steps (delivery point, price, time, validation, payment), in Checkout
- `order-card`: one order, in Orders and inside `order-tracking`
- `order-tracking`: the timeline, the delivery information and the live map, in Tracking

### Design choices

- **One folder per page, with its HTML, CSS and JS** - everything needed to display a page is in one place,
  and a page can change without touching the others.
- **The home page at the root** - it is the entry point served at `/`.
- **One folder per component, with its JS and CSS** - a component is reused: `order-card` in Orders and inside
  `order-tracking`, `cart-card` in Menu and Checkout, `header` on every page.
- **Web components with shadow DOM** - the style of a component cannot leak into a page or another component.
- **`helpers/` for the code shared by several pages** - those calls are written once (`orders-api.js`,
  `ps7-api.js`, `suggestions-api.js`), as is the warning shown on several pages (`notice.js`); a call used by
  only one page stays in that page.
- **Global CSS in `src/styles.less`** - the styles shared by all pages are written once, and each page and
  component only adds its own CSS.
- **All calls go through the gateway with relative URLs (`/api/...`, `/ps7/...`)**.

---

## Running locally

### What you need

- .NET 8 SDK
- Python 3 (for `services.py`)
- Node.js and npm (to build the front end CSS)
- Java + ActiveMQ Classic (we use 5.19.11)
- An internet connection (OpenRouteService and JCDecaux)

### 1. Publish the servers and the gateway

`services.py` starts the programs from the `Releases` folder (not on Git). Do it the first time and after every
`git pull` that changes the code (stop the servers first):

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

To stop everything: `Ctrl+C`, or `py services.py stop` from another terminal. `py services.py help` shows all the commands.

### 4. Start COO

In the COO repository: `mvn compile exec:java@server` (port 9001). Then open `http://localhost:8080/`.

Backend addresses are configured in `gateway/Gateway/Gateway/appsettings.json`.
