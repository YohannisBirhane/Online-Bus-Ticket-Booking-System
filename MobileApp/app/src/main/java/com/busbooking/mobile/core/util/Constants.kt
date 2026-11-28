package com.busbooking.mobile.core.util

object Constants {
    // Centralized placeholder base URL.
    // Configurable for Android emulator (10.0.2.2), local LAN, or staging cloud environments.
    const val DEFAULT_BASE_URL = "http://10.0.2.2:5000/api/"

    // Network timeout constants in seconds
    const val NETWORK_TIMEOUT_SECONDS = 30L

    // Preference / session storage keys
    const val PREF_AUTH_TOKEN = "auth_token"
    const val PREF_USER_ROLE = "user_role"
    const val PREF_USER_ID = "user_id"
    const val PREF_USER_NAME = "user_name"
    const val PREF_USER_EMAIL = "user_email"
}
