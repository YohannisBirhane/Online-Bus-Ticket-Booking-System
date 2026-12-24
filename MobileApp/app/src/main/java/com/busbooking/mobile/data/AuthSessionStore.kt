package com.busbooking.mobile.data

import android.content.Context
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.security.SessionManager

data class MobileSession(
    val accessToken: String,
    val role: String,
    val fullName: String
)

object AuthSessionStore {
    private var sessionManager: SessionManager? = null
    var session: MobileSession? = null
        get() {
            if (field == null) {
                field = sessionManager?.getSession()
            }
            return field
        }
        private set

    fun init(context: Context) {
        if (sessionManager == null) {
            sessionManager = SessionManager.getInstance(context)
            session = sessionManager?.getSession()
        }
    }

    fun save(response: LoginResponse, context: Context? = null): Boolean {
        val token = response.accessToken ?: return false
        val role = response.role ?: return false
        val name = response.fullName ?: return false

        context?.let { init(it) }

        val newSession = MobileSession(token, role, name)
        session = newSession
        sessionManager?.saveSession(token, role, name)
        return true
    }

    fun clear(context: Context? = null) {
        context?.let { init(it) }
        session = null
        sessionManager?.clearSession()
    }
}
