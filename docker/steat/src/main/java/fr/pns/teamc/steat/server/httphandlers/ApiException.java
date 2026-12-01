package fr.pns.teamc.steat.server.httphandlers;

/** Erreur "métier" convertie en réponse HTTP par handle(). */
final class ApiException extends RuntimeException {
    final int status;

    ApiException(int status, String message) {
        super(message);
        this.status = status;
    }
}
