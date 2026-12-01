package fr.pns.teamc.steat.delivery;

public record BadDeliveryEvent(DeliveryInfos infos, DeliveryFailureStatus failureStatus) {
}
