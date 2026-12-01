package fr.pns.teamc.steat.delivery.ps7;

import fr.pns.teamc.steat.other.Location;

import java.util.Locale;
import java.util.Map;

public final class Ps7AddressMapper {

    static final Map<String, String> POSTAL_CODES = Map.of(
            "caluire-et-cuire", "69300",
            "lyon", "69007"
    );

    private Ps7AddressMapper() {}

    public static Ps7Address toPs7(Location location) {
        if (location == null) throw new IllegalArgumentException("Location cannot be null");
        if (location.city() == null || location.city().isBlank()) throw new IllegalArgumentException("The city of the location is missing");
        if (location.road() == null || location.road().isBlank()) throw new IllegalArgumentException("The road of the location is missing");

        String postalCode = POSTAL_CODES.get(location.city().trim().toLowerCase(Locale.ROOT));
        if (postalCode == null) {
            throw new IllegalArgumentException("No postal code known for the city " + location.city());
        }
        String streetNumber = location.number() > 0 ? String.valueOf(location.number()) : "";
        return new Ps7Address(streetNumber, location.road().trim(), postalCode, location.city().trim(),
                location.latitude(), location.longitude());
    }
}
