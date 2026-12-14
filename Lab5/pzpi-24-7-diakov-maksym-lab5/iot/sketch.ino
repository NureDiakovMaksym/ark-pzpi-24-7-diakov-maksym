#include <Arduino.h>
#include <DHT.h>
#include <Preferences.h>
#include <math.h>
#include <WiFi.h>
#include <HTTPClient.h>
#include <WiFiClientSecure.h>
#include <sys/time.h>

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
bool waterSinceSample = false;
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
  Serial.println("WIFI / PING / SERVER <URL>");
  Serial.println("CA RESET / CA <chunk> / CA DONE");
  Serial.println("TIME <unix seconds> / KEY <key> / SYNC");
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

  bool water = digitalRead(WATER_PIN) == LOW || waterSinceSample;
  if (water) waterSinceSample = true;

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
  waterSinceSample = false;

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
  waterSinceSample = false;
  sensorError = false;

  startedAt = millis();
  lastMeasurementAt = startedAt;

  state = State::Running;

  digitalWrite(LEAK_LED, LOW);
  digitalWrite(RUN_LED, HIGH);

  Serial.println("\n=== TEST STARTED ===");

  captureMeasurement();
  lastMeasurementAt = millis();
}

void finishTest() {
  if (state != State::Running) {
    Serial.println("ERROR: No running test");
    return;
  }

  if (digitalRead(WATER_PIN) == LOW && (measurementCount == 0 || !measurements[measurementCount - 1].waterDetected)) waterSinceSample = true;
  if (waterSinceSample) {
    leakDetected = true;
    digitalWrite(LEAK_LED, HIGH);
    if (measurementCount > 0 && millis() - startedAt <= measurements[measurementCount - 1].elapsedMs) delay(1);
    captureMeasurement();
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
             elapsed < durationMs ||
             measurements[measurementCount - 1].elapsedMs < durationMs) {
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
  waterSinceSample = false;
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

String apiBase = "https://example.com";
String deviceKey, caBody, caPem;

bool connectWiFi() {
  if (WiFi.status() == WL_CONNECTED) {
    return true;
  }

  WiFi.mode(WIFI_STA);
  WiFi.begin("Wokwi-GUEST", "", 6);

  Serial.print("Connecting to WiFi");

  uint32_t started = millis();

  while (WiFi.status() != WL_CONNECTED) {
    if (millis() - started >= 15000) {
      Serial.println("\nERROR: WiFi timeout");
      return false;
    }

    delay(250);
    Serial.print(".");
  }

  Serial.println("\nWiFi connected");
  Serial.println(WiFi.localIP());

  return true;
}

void checkServer() {
  if (!connectWiFi()) return;
  WiFiClientSecure client;
  client.setInsecure(); // Public health diagnostics only; no secrets.
  client.setHandshakeTimeout(30);
  HTTPClient http;
  http.setConnectTimeout(20000);
  http.setTimeout(30000);
  if (!http.begin(client, apiBase)) return;
  int code = http.GET();
  Serial.printf("Server HTTP status: %d\n", code);
  if (code > 0) Serial.println(http.getString());
  else Serial.println(HTTPClient::errorToString(code));
  http.end();
}

void syncMeasurements() {
  if (state != State::Finished || measurementCount == 0 || sensorError) {
    Serial.println("ERROR: Valid finished test required"); return;
  }
  if (deviceKey.length() != 64 || caPem.isEmpty() || time(nullptr) < 1700000000) {
    Serial.println("ERROR: Configure KEY, CA and TIME first"); return;
  }
  if (!apiBase.startsWith("https://") || !apiBase.endsWith("/health")) {
    Serial.println("ERROR: HTTPS gateway /health URL required"); return;
  }
  if (!connectWiFi()) return;
  String payload;
  if (!payload.reserve(measurementCount * 145 + 2)) {
    Serial.println("ERROR: Insufficient memory"); return;
  }
  payload = "[";
  for (int i = 0; i < measurementCount; i++) {
    const Measurement& m = measurements[i];
    if (i) payload += ',';
    char entry[192];
    int n = snprintf(entry, sizeof(entry),
        "{\"sequenceNumber\":%lu,\"elapsedMs\":%lu,"
        "\"temperature\":%.2f,\"humidity\":%.2f,"
        "\"waterDetected\":%s}",
        (unsigned long)m.sequence, (unsigned long)m.elapsedMs,
        m.temperature, m.humidity, m.waterDetected ? "true" : "false");
    if (n < 0 || n >= (int)sizeof(entry) || !payload.concat(entry)) {
      Serial.println("ERROR: JSON serialization failed"); return;
    }
  }
  payload += ']';
  WiFiClientSecure client;
  client.setCACert(caPem.c_str());
  client.setHandshakeTimeout(30);
  HTTPClient http;
  http.setConnectTimeout(20000);
  http.setTimeout(60000);
  String url = apiBase.substring(0, apiBase.length() - 7) + "/sync";
  if (!http.begin(client, url)) { Serial.println("ERROR: HTTP begin"); return; }
  http.addHeader("Content-Type", "application/json");
  http.addHeader("X-Device-Key", deviceKey);
  int code = http.POST(payload);
  Serial.printf("SYNC HTTP status: %d\n", code);
  if (code > 0) Serial.println(http.getString());
  else Serial.println(HTTPClient::errorToString(code));
  if (code == 200) Serial.println("SYNC SUCCESS");
  else Serial.println("SYNC FAILED; buffer retained");
  http.end();
}

void handleCommand(String cmd) {
  cmd.trim();

  String original = cmd;

  cmd.toUpperCase();

  if (cmd == "SYNC" || cmd.startsWith("KEY ") || cmd.startsWith("CA ") || cmd.startsWith("TIME ")) {
    if (state == State::Running) { Serial.println("ERROR: Test is running"); return; }
    if (cmd == "SYNC") syncMeasurements();
    else if (cmd.startsWith("KEY ")) { deviceKey = original.substring(4); deviceKey.trim(); Serial.println("Key configured"); }
    else if (cmd == "CA RESET") { caBody = ""; caPem = ""; }
    else if (cmd == "CA DONE") {
      caPem = "-----BEGIN CERTIFICATE-----\n";
      for (unsigned i = 0; i < caBody.length(); i += 64) caPem += caBody.substring(i, i + 64) + "\n";
      caPem += "-----END CERTIFICATE-----\n";
      Serial.println("CA configured");
    } else if (cmd.startsWith("CA ")) { if (caBody.length() < 8192) caBody += original.substring(3); }
    else if (cmd.startsWith("TIME ")) {
      timeval tv = { (time_t)strtoll(original.c_str() + 5, nullptr, 10), 0 };
      settimeofday(&tv, nullptr);
      Serial.println("Clock configured");
    }
    return;
  }

  if (cmd == "WIFI" ||
      cmd == "PING" ||
      cmd.startsWith("SERVER ")) {

    if (state == State::Running) {
      Serial.println("ERROR: Test is running");
      return;
    }

    if (cmd == "WIFI") {
      connectWiFi();
    } else if (cmd == "PING") {
      checkServer();
    } else {
      apiBase = original.substring(7);
      apiBase.trim();
      Serial.println("Server URL updated");
    }

    return;
  }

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
  Serial.println(" LEAKGUARD IoT CLIENT v1.2.1");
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
      if (command.length() < 512) {
        command += c;
      }
    }
  }

  if (state == State::Running) {
    uint32_t now = millis();

    if (digitalRead(WATER_PIN) == LOW) {
      waterSinceSample = true;
      leakDetected = true;
      digitalWrite(LEAK_LED, HIGH);
    }

    if (now - lastMeasurementAt >= intervalMs) {
      captureMeasurement();
      lastMeasurementAt = millis();
      if (millis() - startedAt >= durationMs) finishTest();
    }
    if (state == State::Running && measurementCount >= MAX_MEASUREMENTS) {
      sensorError = true;
      finishTest();
    }
  }

  delay(30);
}