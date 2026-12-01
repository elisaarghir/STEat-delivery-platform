package fr.pns.teamc.steat.persistence;

import com.fasterxml.jackson.databind.ObjectMapper;
import com.fasterxml.jackson.databind.SerializationFeature;
import com.fasterxml.jackson.datatype.jsr310.JavaTimeModule;
import java.io.IOException;
import java.io.UncheckedIOException;
import java.nio.channels.FileChannel;
import java.nio.file.*;

public final class JsonFile<T> {
    private static final ObjectMapper JSON = new ObjectMapper().registerModule(new JavaTimeModule())
            .disable(SerializationFeature.WRITE_DATES_AS_TIMESTAMPS).enable(SerializationFeature.INDENT_OUTPUT);
    private final Path path;
    private final Class<T> type;

    public JsonFile(Path path, Class<T> type) { this.path = path; this.type = type; }
    public static <T> T readResource(String name, Class<T> type) {
        try (var stream = JsonFile.class.getResourceAsStream(name)) {
            if (stream == null) throw new IOException("Missing initial data: " + name);
            T value = JSON.readValue(stream, type);
            if (value == null) throw new IOException("Empty initial data: " + name);
            return value;
        } catch (IOException e) { throw new UncheckedIOException("Cannot load " + name, e); }
    }

    public boolean exists() { return Files.exists(path); }
    public T read() {
        try {
            T value = JSON.readValue(path.toFile(), type);
            if (value == null) throw new IOException("Empty JSON data: " + path);
            return value;
        } catch (IOException e) { throw new UncheckedIOException("Cannot load " + path, e); }
    }
    public synchronized void write(T value) {
        Path temporary = path.resolveSibling(path.getFileName() + ".tmp");
        try {
            Files.createDirectories(path.toAbsolutePath().getParent());
            Files.write(temporary, JSON.writeValueAsBytes(value));
            try (var channel = FileChannel.open(temporary, StandardOpenOption.WRITE)) { channel.force(true); }
            Files.move(temporary, path, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
        } catch (IOException e) { throw new UncheckedIOException("Cannot save " + path, e); }
    }
}
