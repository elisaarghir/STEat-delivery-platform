package fr.pns.teamc.steat.delivery.ps7;

public record Ps7Address(String streetNumber, String streetName, String postalCode, String city,
                         Double latitude, Double longitude) {
    public Ps7Address(String streetNumber, String streetName, String postalCode, String city) {
        this(streetNumber, streetName, postalCode, city, null, null);
    }
}
