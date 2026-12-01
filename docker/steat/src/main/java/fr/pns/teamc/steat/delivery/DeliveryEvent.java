package fr.pns.teamc.steat.delivery;

import java.time.LocalTime;

public record DeliveryEvent(DeliveryInfos infos, LocalTime actualArrivalTime, DeliveryStatus status){ }
