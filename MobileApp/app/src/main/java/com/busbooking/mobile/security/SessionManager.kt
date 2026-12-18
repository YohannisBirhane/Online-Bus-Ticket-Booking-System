package com.busbooking.mobile.security

import android.content.Context
import android.content.SharedPreferences
import android.util.Log
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey
import com.busbooking.mobile.data.MobileSession

class SessionManager(context: Context) {

    private val prefs: SharedPreferences = try {
        val masterKey = MasterKey.Builder(context.applicationContext)
            .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
            .build()

        EncryptedSharedPreferences.create(
            context.applicationContext,
            PREFS_NAME,
            masterKey,
            EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
            EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
        )
    } catch (e: Exception) {
        Log.e("SessionManager", "EncryptedSharedPreferences fallback: ${e.message}")
        context.applicationContext.getSharedPreferences("${PREFS_NAME}_fallback", Context.MODE_PRIVATE)
    }

    fun saveSession(token: String, role: String, fullName: String, email: String? = null): MobileSession {
        prefs.edit().apply {
            putString(KEY_TOKEN, token)
            putString(KEY_ROLE, role)
            putString(KEY_FULL_NAME, fullName)
            if (email != null) putString(KEY_EMAIL, email)
            apply()
        }
        return MobileSession(token, role, fullName)
    }

    fun getSession(): MobileSession? {
        val token = prefs.getString(KEY_TOKEN, null) ?: return null
        val role = prefs.getString(KEY_ROLE, null) ?: return null
        val fullName = prefs.getString(KEY_FULL_NAME, null) ?: return null
        return MobileSession(token, role, fullName)
    }

    fun isLoggedIn(): Boolean {
        return getSession() != null
    }

    fun clearSession() {
        prefs.edit().apply {
            remove(KEY_TOKEN)
            remove(KEY_ROLE)
            remove(KEY_FULL_NAME)
            remove(KEY_EMAIL)
            apply()
        }
    }

    fun setHasSeenGuide(seen: Boolean) {
        prefs.edit().putBoolean(KEY_HAS_SEEN_GUIDE, seen).apply()
    }

    fun hasSeenGuide(): Boolean {
        return prefs.getBoolean(KEY_HAS_SEEN_GUIDE, false)
    }

    companion object {
        private const val PREFS_NAME = "secure_bus_booking_session"
        private const val KEY_TOKEN = "access_token"
        private const val KEY_ROLE = "user_role"
        private const val KEY_FULL_NAME = "user_full_name"
        private const val KEY_EMAIL = "user_email"
        private const val KEY_HAS_SEEN_GUIDE = "has_seen_guide_v1"

        @Volatile
        private var instance: SessionManager? = null

        fun getInstance(context: Context): SessionManager {
            return instance ?: synchronized(this) {
                instance ?: SessionManager(context.applicationContext).also { instance = it }
            }
        }
    }
}
