#include <Arduino.h>
#include <DHT.h>
#include <Preferences.h>
#include <math.h>

constexpr int DHT_PIN = 15;
constexpr int WATER_PIN = 27;
constexpr int START_PIN = 18;
constexpr int STOP_PIN = 19;
constexpr int LEAK_LED = 25;
constexpr int RUN_LED = 26;

constexpr int MAX_MEASUREMENTS = 500;

DHT dht(DHT_PIN, DHT22);
Preferences preferences;

enum class State {
  Idle,
  Running,
  Finished
};

struct Measurement {
  uint32_t sequence;
  uint32_t elapsedMs;
  float temperature;
  float humidity;
  bool waterDetected;
};

Measurement measurements[MAX_MEASUREMENTS];

State state = State::Idle;

int measurementCount = 0;

float humidityThreshold = 80.0;
uint32_t intervalMs = 2000;
uint32_t durationMs = 30000;

uint32_t startedAt = 0;
uint32_t lastMeasurementAt = 0;

bool leakDetected = false;
bool sensorError = false;
bool lastStart = HIGH;
bool lastStop = HIGH;

String command;

void printSettings() {
  Serial.println("\n=== SETTINGS ===");
  Serial.printf("Humidity threshold: %.1f%%\n",
                humidityThreshold);
  Serial.printf("Interval: %lu ms\n",
                (unsigned long)intervalMs);
  Serial.printf("Duration: %lu ms\n",
                (unsigned long)durationMs);
}

void saveSettings() {
  preferences.putFloat("threshold", humidityThreshold);
  preferences.putUInt("interval", intervalMs);
  preferences.putUInt("duration", durationMs);
}

void loadSettings() {
  humidityThreshold =
      preferences.getFloat("threshold", 80.0);

  intervalMs =
      preferences.getUInt("interval", 2000);

  durationMs =
      preferences.getUInt("duration", 30000);
}

void printHelp() {
  Serial.println("\n=== COMMANDS ===");
  Serial.println("START");
  Serial.println("STOP");
  Serial.println("STATUS");
  Serial.println("SETTINGS");
  Serial.println("THRESHOLD 80");
  Serial.println("INTERVAL 2000");
  Serial.println("DURATION 30000");
  Serial.println("EXPORT");
  Serial.println("RESET");
  Serial.println("HELP");
}

void printMeasurement(const Measurement& m) {
  Serial.printf(
      "#%lu | %lu ms | T=%.2f C | H=%.2f%% | Water=%s\n",
      (unsigned long)m.sequence,
      (unsigned long)m.elapsedMs,
      m.temperature,
      m.humidity,
      m.waterDetected ? "YES" : "NO");
}

void captureMeasurement() {
  if (measurementCount >= MAX_MEASUREMENTS) {
    sensorError = true;
    return;
  }

  float temperature = dht.readTemperature();
  float humidity = dht.readHumidity();

  bool water = digitalRead(WATER_PIN) == LOW;

  if (water) {
    leakDetected = true;
    digitalWrite(LEAK_LED, HIGH);
  }

  if (isnan(temperature) || isnan(humidity)) {
    sensorError = true;
    Serial.println("ERROR: DHT22 reading failed");
    return;
  }

  Measurement m;

  m.sequence = measurementCount + 1;
  m.elapsedMs = millis() - startedAt;
  m.temperature = temperature;
  m.humidity = humidity;
  m.waterDetected = water;

  measurements[measurementCount++] = m;

  printMeasurement(m);

  if (water || humidity >= humidityThreshold) {
    leakDetected = true;

    digitalWrite(LEAK_LED, HIGH);

    Serial.println("WARNING: LEAK DETECTED");
  }
}

void startTest() {
  if (state != State::Idle) {
    Serial.println("ERROR: Reset required");
    return;
  }

  measurementCount = 0;
  leakDetected = false;
  sensorError = false;

  startedAt = millis();
  lastMeasurementAt = startedAt;

  state = State::Running;

  digitalWrite(LEAK_LED, LOW);
  digitalWrite(RUN_LED, HIGH);

  Serial.println("\n=== TEST STARTED ===");

  captureMeasurement();
}

void finishTest() {
  if (state != State::Running) {
    Serial.println("ERROR: No running test");
    return;
  }

  uint32_t elapsed = millis() - startedAt;

  state = State::Finished;

  digitalWrite(RUN_LED, LOW);

  Serial.println("\n=== TEST FINISHED ===");

  Serial.printf("Measurements: %d\n", measurementCount);

  if (leakDetected) {
    Serial.println("Result: FAILED");
  } else if (sensorError ||
             measurementCount == 0 ||
             elapsed < durationMs) {
    Serial.println("Result: INCOMPLETE");
  } else {
    Serial.println("Result: PASSED");
  }

  Serial.println("Use EXPORT to read buffered data.");
}

void exportMeasurements() {
  if (state == State::Running) {
    Serial.println("ERROR: Finish the test first");
    return;
  }

  Serial.println("\n=== JSON EXPORT ===");
  Serial.println("[");

  for (int i = 0; i < measurementCount; i++) {
    const Measurement& m = measurements[i];

    Serial.printf(
        "  {\"sequenceNumber\":%lu,"
        "\"elapsedMs\":%lu,"
        "\"temperature\":%.2f,"
        "\"humidity\":%.2f,"
        "\"waterDetected\":%s,"
        "\"isSimulated\":true}%s\n",
        (unsigned long)m.sequence,
        (unsigned long)m.elapsedMs,
        m.temperature,
        m.humidity,
        m.waterDetected ? "true" : "false",
        i < measurementCount - 1 ? "," : "");
  }

  Serial.println("]");
  Serial.println("=== END EXPORT ===");
}

void resetTest() {
  if (state == State::Running) {
    Serial.println("ERROR: Stop test first");
    return;
  }

  state = State::Idle;
  measurementCount = 0;
  leakDetected = false;
  sensorError = false;

  digitalWrite(LEAK_LED, LOW);
  digitalWrite(RUN_LED, LOW);

  Serial.println("Device ready");
}

void printStatus() {
  Serial.println("\n=== DEVICE STATUS ===");

  switch (state) {
    case State::Idle:
      Serial.println("State: IDLE");
      break;

    case State::Running:
      Serial.println("State: RUNNING");
      break;

    case State::Finished:
      Serial.println("State: FINISHED");
      break;
  }

  Serial.printf("Buffered measurements: %d\n",
                measurementCount);

  Serial.printf("Leak detected: %s\n",
                leakDetected ? "YES" : "NO");

  Serial.printf("Sensor error: %s\n",
                sensorError ? "YES" : "NO");
}

void handleCommand(String cmd) {
  cmd.trim();
  cmd.toUpperCase();

  if (cmd == "START") {
    startTest();
  } else if (cmd == "STOP") {
    finishTest();
  } else if (cmd == "STATUS") {
    printStatus();
  } else if (cmd == "SETTINGS") {
    printSettings();
  } else if (cmd == "EXPORT") {
    exportMeasurements();
  } else if (cmd == "RESET") {
    resetTest();
  } else if (cmd == "HELP") {
    printHelp();
  } else if (
      cmd.startsWith("THRESHOLD ") ||
      cmd.startsWith("INTERVAL ") ||
      cmd.startsWith("DURATION ")) {

    if (state == State::Running) {
      Serial.println("ERROR: Test is running");
      return;
    }

    if (cmd.startsWith("THRESHOLD ")) {
      float value = cmd.substring(10).toFloat();

      if (value > 0 && value <= 100) {
        humidityThreshold = value;
        saveSettings();
        Serial.println("Threshold updated");
      } else {
        Serial.println("ERROR: Invalid threshold");
      }

    } else if (cmd.startsWith("INTERVAL ")) {
      long value = cmd.substring(9).toInt();

      if (value >= 2000 && value <= 60000) {
        intervalMs = value;
        saveSettings();
        Serial.println("Interval updated");
      } else {
        Serial.println("ERROR: Invalid interval");
      }

    } else if (cmd.startsWith("DURATION ")) {
      long value = cmd.substring(9).toInt();

      if (value >= 5000 && value <= 600000) {
        durationMs = value;
        saveSettings();
        Serial.println("Duration updated");
      } else {
        Serial.println("ERROR: Invalid duration");
      }
    }

    printSettings();

  } else {
    Serial.println("ERROR: Unknown command");
  }
}

void setup() {
  Serial.begin(115200);

  pinMode(WATER_PIN, INPUT_PULLUP);
  pinMode(START_PIN, INPUT_PULLUP);
  pinMode(STOP_PIN, INPUT_PULLUP);

  pinMode(LEAK_LED, OUTPUT);
  pinMode(RUN_LED, OUTPUT);

  digitalWrite(LEAK_LED, LOW);
  digitalWrite(RUN_LED, LOW);

  dht.begin();

  preferences.begin("leakguard", false);

  loadSettings();

  delay(2000);

  Serial.println("\n==========================");
  Serial.println(" LEAKGUARD IoT CLIENT v1");
  Serial.println(" ESP32 - Simulation Mode");
  Serial.println("==========================");

  printSettings();
  printHelp();
}

void loop() {
  bool startPressed = digitalRead(START_PIN);
  bool stopPressed = digitalRead(STOP_PIN);

  if (lastStart == HIGH && startPressed == LOW) {
    startTest();
  }

  if (lastStop == HIGH && stopPressed == LOW) {
    finishTest();
  }

  lastStart = startPressed;
  lastStop = stopPressed;

  while (Serial.available()) {
    char c = Serial.read();

    if (c == '\n') {
      handleCommand(command);
      command = "";
    } else if (c != '\r') {
      if (command.length() < 128) {
        command += c;
      }
    }
  }

  if (state == State::Running) {
    uint32_t now = millis();

    if (digitalRead(WATER_PIN) == LOW) {
      leakDetected = true;
      digitalWrite(LEAK_LED, HIGH);
    }

    if (now - lastMeasurementAt >= intervalMs) {
      lastMeasurementAt = now;
      captureMeasurement();
    }

    if (now - startedAt >= durationMs ||
        measurementCount >= MAX_MEASUREMENTS) {
      finishTest();
    }
  }

  delay(30);
}