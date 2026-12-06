package com.busbooking.mobile.core.session

import android.content.Context
import android.content.SharedPreferences
import com.busbooking.mobile.core.model.UserRole
import com.busbooking.mobile.core.model.UserSession
import com.busbooking.mobile.core.util.Constants

/**
 * SharedPreferences-backed [SessionManager] for keeping login state across app restarts.
 */
class SharedPreferencesSessionManager(context: Context) : SessionManager {

    private val prefs: SharedPreferences = context.applicationContext.getSharedPreferences(
        Constants.PREF_FILE_NAME,
        Context.MODE_PRIVATE
    )

    override fun saveSession(session: UserSession) {
        prefs.edit()
            .putString(Constants.PREF_AUTH_TOKEN, session.token)
            .putString(Constants.PREF_USER_ID, session.userId)
            .putString(Constants.PREF_USER_NAME, session.fullName)
            .putString(Constants.PREF_USER_EMAIL, session.email)
            .putString(Constants.PREF_USER_PHONE, session.phone)
            .putString(Constants.PREF_USER_ROLE, session.role.roleName)
            .apply()
    }

    override fun getSession(): UserSession? {
        val token = getToken()?.takeIf { it.isNotBlank() } ?: return null
        val role = UserRole.fromString(prefs.getString(Constants.PREF_USER_ROLE, null))
        if (!role.isMobileSupported) return null

        return UserSession(
            token = token,
            userId = prefs.getString(Constants.PREF_USER_ID, "") ?: "",
            fullName = prefs.getString(Constants.PREF_USER_NAME, "") ?: "",
            email = prefs.getString(Constants.PREF_USER_EMAIL, "") ?: "",
            phone = prefs.getString(Constants.PREF_USER_PHONE, "") ?: "",
            role = role
        )
    }

    override fun getToken(): String? = prefs.getString(Constants.PREF_AUTH_TOKEN, null)

    override fun isLoggedIn(): Boolean = getSession() != null

    override fun clearSession() {
        prefs.edit().clear().apply()
    }
}
