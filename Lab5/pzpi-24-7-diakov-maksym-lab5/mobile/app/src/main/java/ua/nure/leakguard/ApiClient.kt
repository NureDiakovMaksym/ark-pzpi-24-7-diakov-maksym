package ua.nure.leakguard

import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL

object ApiClient {

    private const val BASE_URL =
        "http://10.0.2.2:5090/api"

    var token: String? = null
        private set

    var userId: String? = null
        private set

    fun login(email: String, password: String): JSONObject {
        val body = JSONObject()
            .put("email", email)
            .put("password", password)

        val result = JSONObject(
            request("/auth/login", "POST", body)
        )

        token = result.getString("accessToken")
        userId = result.getString("userId")

        return result
    }

    fun logout() {
        token = null
        userId = null
    }

    fun request(
        path: String,
        method: String = "GET",
        body: JSONObject? = null
    ): String {

        val connection = URL(BASE_URL + path)
            .openConnection() as HttpURLConnection

        try {
            connection.requestMethod = method
            connection.connectTimeout = 10000
            connection.readTimeout = 90000

            connection.setRequestProperty(
                "Accept",
                "application/json"
            )

            token?.let {
                connection.setRequestProperty(
                    "Authorization",
                    "Bearer $it"
                )
            }

            if (body != null) {
                connection.doOutput = true

                connection.setRequestProperty(
                    "Content-Type",
                    "application/json; charset=utf-8"
                )

                connection.outputStream.use {
                    it.write(
                        body.toString().toByteArray(Charsets.UTF_8)
                    )
                }
            }

            val status = connection.responseCode

            val stream = if (status in 200..299) {
                connection.inputStream
            } else {
                connection.errorStream
            }

            val response = stream?.bufferedReader()?.use {
                it.readText()
            } ?: ""

            if (status !in 200..299) {
                throw IllegalStateException(
                    "HTTP $status: $response"
                )
            }

            return response

        } finally {
            connection.disconnect()
        }
    }
}
