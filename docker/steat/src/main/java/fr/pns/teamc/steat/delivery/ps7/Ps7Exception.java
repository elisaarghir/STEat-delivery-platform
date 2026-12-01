package fr.pns.teamc.steat.delivery.ps7;

public class Ps7Exception extends RuntimeException {

    private final int status;

    public Ps7Exception(int status, String message) {
        super(message);
        this.status = status;
    }

    public Ps7Exception(String message, Throwable cause) {
        super(message, cause);
        this.status = 0;
    }

    public int status() {
        return status;
    }

    public boolean unreachable() {
        return status == 0;
    }
}
