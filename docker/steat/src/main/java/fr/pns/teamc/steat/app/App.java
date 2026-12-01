package fr.pns.teamc.steat.app;

import fr.pns.teamc.steat.catalog.CatalogService;
import fr.pns.teamc.steat.delivery.DeliveryService;
import fr.pns.teamc.steat.delivery.DeliveryStatus;
import fr.pns.teamc.steat.delivery.ps7.HttpDeliveryService;
import fr.pns.teamc.steat.delivery.ps7.Ps7Client;
import fr.pns.teamc.steat.monitoring.AdministratorNotifier;
import fr.pns.teamc.steat.monitoring.Alert;
import fr.pns.teamc.steat.monitoring.AlertStore;
import fr.pns.teamc.steat.monitoring.DelayRule;
import fr.pns.teamc.steat.monitoring.DeliveryMonitor;
import fr.pns.teamc.steat.monitoring.FailureRateRule;
import fr.pns.teamc.steat.monitoring.LoggerAdministratorNotifier;
import fr.pns.teamc.steat.monitoring.MultiAdministratorNotifier;
import fr.pns.teamc.steat.monitoring.delivery.BadDeliveryMonitor;
import fr.pns.teamc.steat.order.OrderController;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.order.OrderSaver;
import fr.pns.teamc.steat.payment.ExternalPaymentService;
import fr.pns.teamc.steat.payment.PaymentService;
import fr.pns.teamc.steat.persistence.JsonDatabase;
import fr.pns.teamc.steat.persistence.JsonFile;
import fr.pns.teamc.steat.recommendation.AIRecommendationStrategy;
import fr.pns.teamc.steat.recommendation.LocalFallbackStrategy;
import fr.pns.teamc.steat.recommendation.AIClientFactory;
import fr.pns.teamc.steat.recommendation.RecommendationStrategy;
import fr.pns.teamc.steat.recommendation.ResilientRecommendationStrategy;
import fr.pns.teamc.steat.recommendation.SuggestionValidator;
import fr.pns.teamc.steat.recommendation.UserTasteProfileProvider;
import fr.pns.teamc.steat.user.UserManager;

import java.nio.file.Files;
import java.nio.file.Path;
import java.util.List;
import java.util.Random;
import java.util.logging.Logger;

public class App {

    private static final Logger LOGGER = Logger.getLogger(App.class.getName());
    private final static String VERSION = "0.1";
    private final OrderController orderController;
    private final CatalogService catalogService;
    private final DeliveryService deliveryService;
    private final PaymentService paymentService;
    private final BadDeliveryMonitor badDeliveryMonitor;
    private final UserManager userManager;
    private final RecommendationStrategy recommendationStrategy;
    private final FailureRateRule failureRateRule;
    private final AlertStore alertStore;

    private App() {
        deliveryService = createDeliveryService();
        paymentService = "random".equalsIgnoreCase(System.getProperty("steat.payment"))
                ? new ExternalPaymentService()
                : new ExternalPaymentService(new Random(), true);
        orderController = new OrderController(this);
        Path dataDirectory = Boolean.getBoolean("steat.persistence")
                ? Path.of(System.getProperty("steat.dataDir", "data")) : null;
        boolean seed = dataDirectory == null || !Files.exists(dataDirectory.resolve("coo.json"));
        catalogService = new CatalogService(seed);
        userManager = new UserManager(seed);
        deliveryService.addDeliveryListener(orderController.getOrderSaver());
        badDeliveryMonitor = new BadDeliveryMonitor(paymentService);
        deliveryService.addBadDeliveryListener(badDeliveryMonitor);
        failureRateRule = new FailureRateRule();
        alertStore = dataDirectory == null ? new AlertStore()
                : new AlertStore(new JsonFile<>(dataDirectory.resolve("alerts.json"), Alert[].class));
        AdministratorNotifier notifier = new MultiAdministratorNotifier(List.of(new LoggerAdministratorNotifier(), alertStore));
        deliveryService.addDeliveryListener(new DeliveryMonitor(List.of(new DelayRule(), failureRateRule), notifier));

        SuggestionValidator validator = new SuggestionValidator(catalogService);
        recommendationStrategy = new ResilientRecommendationStrategy(
                new AIRecommendationStrategy(AIClientFactory.create(catalogService), validator,
                        new UserTasteProfileProvider(orderController.getOrderSaver())),
                new LocalFallbackStrategy(orderController.getOrderSaver(), userManager, validator));
        AIClientFactory.startLocalModel(); // starts Ollama and loads the model in the background (local AI only)

        if (dataDirectory != null) {
            new JsonDatabase(dataDirectory, catalogService, userManager, orderController.getOrderSaver());
        }
        restoreFailureRate(failureRateRule, orderController.getOrderSaver());
        if (deliveryService instanceof HttpDeliveryService ps7) {
            resumeDeliveries(ps7, orderController.getOrderSaver());
        }
    }

    static int resumeDeliveries(HttpDeliveryService ps7, OrderSaver orders) {
        int resumed = (int) orders.all().stream()
                .filter(order -> order.deliveryStatus() == DeliveryStatus.PENDING || order.deliveryStatus() == DeliveryStatus.PREPARING
                        || order.deliveryStatus() == DeliveryStatus.IN_PROGRESS)
                .filter(order -> ps7.resume(order.deliveryInfos()))
                .count();
        if (resumed > 0) {
            LOGGER.info("Following again " + resumed + " PS7 deliveries saved before the restart");
        }
        return resumed;
    }

    public static int restoreFailureRate(FailureRateRule rule, OrderSaver orders) {
        List<DeliveryStatus> finished = orders.all().stream()
                .map(OrderInfos::deliveryStatus)
                .filter(status -> status == DeliveryStatus.SUCCESS || status == DeliveryStatus.FAILED)
                .toList();
        rule.restore(finished);
        if (!finished.isEmpty()) {
            LOGGER.info("Failure rate restored from " + rule.deliveries() + " saved deliveries: "
                    + rule.failures() + " failed (" + rule.rate() + "%)");
        }
        return rule.deliveries();
    }

    private static DeliveryService createDeliveryService() {
        HttpDeliveryService ps7 = new HttpDeliveryService(new Ps7Client(
                System.getProperty("steat.ps7.core", "http://localhost:8000"),
                System.getProperty("steat.ps7.order", "http://localhost:8003")));
        ps7.startPolling();
        return ps7;
    }

    public OrderController getOrderController(){
        return orderController;
    }
    public CatalogService getCatalogService(){return catalogService;}
    public DeliveryService getDeliveryService(){return deliveryService;}
    public PaymentService getPaymentService(){return paymentService;}
    public BadDeliveryMonitor getBadDeliveryMonitor() { return badDeliveryMonitor; }
    public UserManager getUserManager(){return userManager;}
    public RecommendationStrategy getRecommendationStrategy(){return recommendationStrategy;}
    public FailureRateRule getFailureRateRule(){return failureRateRule;}
    public AlertStore getAlertStore(){return alertStore;}

    private static class AppHolder {
        private static final App INSTANCE = new App();
    }

    public static String getVersion(){
        return VERSION;
    }

    public static Session createSession(){
        return new Session(AppHolder.INSTANCE);
    }
}
