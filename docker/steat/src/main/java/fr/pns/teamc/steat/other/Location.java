package fr.pns.teamc.steat.other;

public record Location(String city, String road, int number, Double latitude, Double longitude) {
    public Location(String city, String road, int number) {
        this(city, road, number, null, null);
    }
}
