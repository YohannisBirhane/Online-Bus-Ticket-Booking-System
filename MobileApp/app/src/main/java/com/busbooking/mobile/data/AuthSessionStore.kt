package com.busbooking.mobile.data

import com.busbooking.mobile.model.LoginResponse

data class MobileSession(
    val accessToken: String,
    val role: String,
    val fullName: String
)

object AuthSessionStore {
    var session: MobileSession? = null
        private set

    fun save(response: LoginResponse): Boolean {
        val token = response.accessToken ?: return false
        val role = response.role ?: return false
        val name = response.fullName ?: return false
        session = MobileSession(token, role, name)
        return true
    }

    fun clear() {
        session = null
    }
}
