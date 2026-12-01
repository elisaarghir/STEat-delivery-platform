package fr.pns.teamc.steat.delivery;

public interface DeliveryEventListener {
    void onDeliveryUpdate(DeliveryEvent event);
    void onDeliveryFailure(DeliveryEvent event);
}
