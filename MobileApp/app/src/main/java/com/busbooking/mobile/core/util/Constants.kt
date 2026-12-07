package com.busbooking.mobile.core.util

/**
 * Centralized application constants for networking and local session storage.
 */
object Constants {
    // 10.0.2.2 maps to host machine localhost from the Android Emulator.
    const val DEFAULT_BASE_URL = "http://10.0.2.2:5000/api/"
    const val NETWORK_TIMEOUT_SECONDS = 30L

    // SharedPreferences storage file and keys
    const val PREF_FILE_NAME = "bus_booking_session_prefs"
    const val PREF_AUTH_TOKEN = "auth_token"
    const val PREF_USER_ID = "user_id"
    const val PREF_USER_NAME = "user_name"
    const val PREF_USER_EMAIL = "user_email"
    const val PREF_USER_PHONE = "user_phone"
    const val PREF_USER_ROLE = "user_role"
}
