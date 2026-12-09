package com.busbooking.mobile.core.session

import com.busbooking.mobile.core.model.UserSession

/**
 * Contract for persisting and retrieving the authenticated user's session.
 */
interface SessionManager {
    fun saveSession(session: UserSession)
    fun getSession(): UserSession?
    fun getToken(): String?
    fun isLoggedIn(): Boolean
    fun clearSession()
}
