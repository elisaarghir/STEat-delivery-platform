package fr.pns.teamc.steat.server;

import com.sun.net.httpserver.HttpServer;
import fr.pns.teamc.steat.app.App;
import fr.pns.teamc.steat.app.Session;
import fr.pns.teamc.steat.catalog.CatalogService;
import fr.pns.teamc.steat.server.httphandlers.AdminHttpHandler;
import fr.pns.teamc.steat.server.httphandlers.CatalogHttpHandler;
import fr.pns.teamc.steat.server.httphandlers.DeliveryHttpHandler;
import fr.pns.teamc.steat.server.httphandlers.IncidentHttpHandler;
import fr.pns.teamc.steat.server.httphandlers.OrderHttpHandler;
import fr.pns.teamc.steat.server.httphandlers.OrderStore;
import fr.pns.teamc.steat.server.httphandlers.PaymentHttpHandler;
import fr.pns.teamc.steat.server.httphandlers.UserHttpHandler;
import fr.pns.teamc.steat.user.UserManager;

import java.io.IOException;
import java.net.InetSocketAddress;
import java.util.logging.Logger;

public class SteatHttpServer {

    public static final int DEFAULT_PORT = 9001;
    private static final Logger logger = Logger.getLogger("SteatHttpServer");

    private HttpServer server;

    public static void main(String[] args) throws IOException {
        System.setProperty("steat.persistence", "true");
        Session session = App.createSession();
        logger.info("Deliveries are handled by PS7");
        var http = new SteatHttpServer();
        Runtime.getRuntime().addShutdownHook(new Thread(http::stop));
        http.start(Integer.getInteger("steat.port", DEFAULT_PORT), session);
    }

    public void start(int port, Session session) throws IOException {
        UserManager userManager = session.getUserManager();
        CatalogService catalogService = session.getCatalogService();
        OrderStore orders = new OrderStore(session);

        server = HttpServer.create(new InetSocketAddress(port), 0);
        server.createContext("/api/user", new UserHttpHandler(userManager));
        server.createContext("/api/catalog", new CatalogHttpHandler(catalogService, userManager));
        server.createContext("/api/order", new OrderHttpHandler(session, orders));
        server.createContext("/api/delivery", new DeliveryHttpHandler(session, orders));
        server.createContext(IncidentHttpHandler.BASE_PATH, new IncidentHttpHandler(session));
        server.createContext("/api/payment", new PaymentHttpHandler(session, orders));
        server.createContext("/api/admin", new AdminHttpHandler(session));
        server.setExecutor(null); // executor par défaut
        server.start();
        logger.info("Steat server started on port " + port);
    }

    public void stop() {
        if (server != null) server.stop(0);
    }
}
