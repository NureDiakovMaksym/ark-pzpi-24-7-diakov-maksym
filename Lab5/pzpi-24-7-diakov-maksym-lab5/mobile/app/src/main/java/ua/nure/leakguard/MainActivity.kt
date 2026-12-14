package ua.nure.leakguard

import android.app.Activity
import android.os.Bundle
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Color
import android.provider.MediaStore
import android.text.InputType
import android.view.View
import android.widget.*
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import androidx.activity.ComponentActivity
import androidx.activity.result.contract.ActivityResultContracts
import org.json.JSONArray
import org.json.JSONObject

class MainActivity : ComponentActivity() {

    private lateinit var root: LinearLayout
    private var selectedTest: String? = null
    private var selectedContainer: String? = null
    private var accountName = ""

    private val bgColor = Color.rgb(11, 16, 25)
    private val panelColor = Color.rgb(19, 29, 43)
    private val accent = Color.rgb(45, 212, 191)
    private val fgColor = Color.rgb(226, 232, 240)

    private val qrScanner = registerForActivityResult(
        ScanContract()
    ) { result ->
        result.contents?.let { code ->
            findContainer(code)
        }
    }

    private val camera = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        if (result.resultCode == Activity.RESULT_OK) {
            @Suppress("DEPRECATION")
            val bitmap = result.data?.extras?.get("data") as? Bitmap

            if (bitmap != null) {
                val testId = selectedTest

                if (testId == null) {
                    notifyUser("Спочатку оберіть випробування")
                } else {
                    val file = java.io.File(
                        filesDir,
                        "seal-$testId.jpg"
                    )

                    try {
                        file.outputStream().use {
                            check(bitmap.compress(
                                Bitmap.CompressFormat.JPEG, 90, it
                            ))
                        }

                        showPhoto(bitmap)
                        notifyUser("Фото збережено локально")
                    } catch (e: Exception) {
                        notifyUser(e.message ?: "Помилка збереження")
                    }
                }
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        showLogin()
    }

    private fun screen(title: String) {
        window.statusBarColor = bgColor
        window.navigationBarColor = bgColor

        root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(32, 32, 32, 32)
            setBackgroundColor(bgColor)
        }

        val scroll = ScrollView(this).apply {
            addView(root)
            setBackgroundColor(bgColor)
        }

        setContentView(scroll)

        text("LEAKGUARD / MOBILE", 12f, accent)
        text(title, 28f)
    }

    private fun text(
        value: String,
        size: Float = 16f,
        color: Int = fgColor
    ): TextView {

        val view = TextView(this).apply {
            this.text = value
            textSize = size
            setTextColor(color)
            setPadding(8, 16, 8, 16)
            setTextIsSelectable(true)
        }

        root.addView(view)
        return view
    }

    private fun button(
        label: String,
        action: () -> Unit
    ) {
        val view = Button(this).apply {
            text = label
            isAllCaps = false
            setTextColor(bgColor)
            backgroundTintList =
                android.content.res.ColorStateList.valueOf(accent)

            setOnClickListener {
                action()
            }
        }

        root.addView(view)
    }

    private fun input(
        hint: String,
        password: Boolean = false
    ): EditText {

        val field = EditText(this).apply {
            this.hint = hint
            setTextColor(fgColor)
            setHintTextColor(Color.GRAY)

            inputType = if (password) {
                InputType.TYPE_CLASS_TEXT or
                    InputType.TYPE_TEXT_VARIATION_PASSWORD
            } else {
                InputType.TYPE_CLASS_TEXT
            }
        }

        root.addView(field)
        return field
    }

    private fun notifyUser(message: String) {
        Toast.makeText(
            this,
            message,
            Toast.LENGTH_LONG
        ).show()
    }

    private fun <T> task(
        work: () -> T,
        complete: (T) -> Unit
    ) {
        val currentScreen = root

        Thread {
            try {
                val result = work()

                runOnUiThread {
                    if (!isFinishing && root === currentScreen) {
                        complete(result)
                    }
                }
            } catch (e: Exception) {
                runOnUiThread {
                    if (!isFinishing && root === currentScreen) {
                        notifyUser(e.message ?: "Помилка API")
                    }
                }
            }
        }.start()
    }

    private fun showLogin() {
        screen("Вхід до системи")

        text("Контроль герметичності контейнерів")

        val email = input("Електронна пошта")
        email.inputType =
            InputType.TYPE_CLASS_TEXT or
                InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS

        val password = input("Пароль", true)

        button("Увійти") {
            val emailValue = email.text.toString()
            val passwordValue = password.text.toString()

            task({
                ApiClient.login(emailValue, passwordValue)
            }) { result ->
                accountName = result.getString("name")
                password.text.clear()
                showDashboard()
            }
        }
    }

    private fun showDashboard() {
        screen("Панель оператора")

        text("Користувач: $accountName")

        button("Випробування") {
            loadTests()
        }

        button("Сканувати QR-код") {
            val options = ScanOptions()
                .setDesiredBarcodeFormats(ScanOptions.QR_CODE)
                .setPrompt("Скануйте QR-код контейнера")
                .setBeepEnabled(false)
                .setOrientationLocked(false)

            qrScanner.launch(options)
        }

        val serial = input("Серійний номер контейнера")

        button("Знайти контейнер вручну") {
            findContainer(serial.text.toString())
        }

        button("Вийти") {
            ApiClient.logout()
            selectedTest = null
            selectedContainer = null
            showLogin()
        }
    }

    private fun parseList(response: String): JSONArray {
        return if (response.trim().startsWith("[")) {
            JSONArray(response)
        } else {
            JSONObject(response).getJSONArray("items")
        }
    }

    private fun findContainer(code: String) {
        task({
            val rows = parseList(
                ApiClient.request("/containers")
            )

            (0 until rows.length())
                .map { rows.getJSONObject(it) }
                .firstOrNull {
                    it.optString("serialNumber")
                        .equals(code.trim(), true) ||
                    it.optString("id")
                        .equals(code.trim(), true)
                }
        }) { container ->

            if (container == null) {
                notifyUser("Контейнер не знайдено")
            } else {
                selectedContainer = container.getString("id")

                screen("Контейнер")

                text(container.getString("name"), 22f)
                text(container.getString("serialNumber"))
                text("Статус: ${container.getString("status")}")

                button("Випробування контейнера") {
                    loadTests(selectedContainer)
                }

                button("Назад") {
                    showDashboard()
                }
            }
        }
    }

    private fun loadTests(containerId: String? = null) {
        task({
            parseList(ApiClient.request("/tests"))
        }) { rows ->

            screen("Випробування")

            var count = 0

            for (i in 0 until rows.length()) {
                val test = rows.getJSONObject(i)

                if (containerId != null &&
                    test.optString("containerId") != containerId) {
                    continue
                }

                count++

                val id = test.getString("id")
                val status = test.getString("status")

                button("$status / ${id.take(8)}") {
                    showTest(id)
                }
            }

            if (count == 0) {
                text("Випробувань не знайдено")
            }

            button("Назад") {
                showDashboard()
            }
        }
    }

    private fun showTest(id: String) {
        selectedTest = id

        task({
            JSONObject(ApiClient.request("/tests/$id"))
        }) { test ->

            screen("Протокол випробування")

            val status = test.getString("status")

            text("ID: $id", 12f)
            text("Статус: $status", 22f, accent)

            text(
                "Тривалість: " +
                    test.optInt("plannedDurationSeconds") + " с"
            )

            text(
                "Поріг вологості: " +
                    test.optDouble("humidityThreshold") + "%"
            )

            if (status == "Planned") {
                button("Почати випробування") {
                    lifecycle(id, "start")
                }
            }

            if (status == "Running") {
                button("Завершити випробування") {
                    lifecycle(id, "finish")
                }

                button("Скасувати випробування") {
                    lifecycle(id, "cancel")
                }
            }

            button("Фото ущільнення") {
                try {
                    camera.launch(
                        Intent(MediaStore.ACTION_IMAGE_CAPTURE)
                    )
                } catch (e: Exception) {
                    notifyUser("Камера недоступна")
                }
            }

            val photo = java.io.File(filesDir, "seal-$id.jpg")

            if (photo.exists()) {
                val bitmap =
                    android.graphics.BitmapFactory.decodeFile(
                        photo.absolutePath
                    )

                if (bitmap != null) {
                    showPhoto(bitmap)
                }
            }

            button("Телеметрія") {
                showResult(
                    "Телеметрія",
                    "/measurements/test/$id",
                    id
                )
            }

            button("Підсумок") {
                showResult(
                    "Підсумок",
                    "/tests/$id/summary",
                    id
                )
            }

            button("AI-звіт") {
                showResult(
                    "AI-звіт",
                    "/tests/$id/report?useLlm=true",
                    id
                )
            }

            button("Оновити") {
                showTest(id)
            }

            button("Назад") {
                loadTests()
            }
        }
    }

    private fun lifecycle(id: String, action: String) {

        val body = when (action) {
            "finish" -> JSONObject().put(
                "notes",
                "Завершено через Android"
            )

            "cancel" -> JSONObject().put(
                "reason",
                "Скасовано через Android"
            )

            else -> null
        }

        task({
            ApiClient.request(
                "/tests/$id/$action",
                "POST",
                body
            )
        }) {
            notifyUser("Операцію виконано")
            showTest(id)
        }
    }

    private fun showResult(
        title: String,
        path: String,
        id: String
    ) {

        task({
            val response = ApiClient.request(path)

            if (response.trim().startsWith("[")) {
                JSONArray(response).toString(2)
            } else {
                JSONObject(response).toString(2)
            }
        }) { result ->

            screen(title)
            text(result, 13f)

            button("Назад") {
                showTest(id)
            }
        }
    }

    private fun showPhoto(bitmap: Bitmap) {
        val image = ImageView(this).apply {
            setImageBitmap(bitmap)
            adjustViewBounds = true
            setBackgroundColor(panelColor)
        }

        root.addView(image)
    }
}

