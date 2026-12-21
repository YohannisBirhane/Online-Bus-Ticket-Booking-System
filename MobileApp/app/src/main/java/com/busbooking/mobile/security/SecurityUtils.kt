package com.busbooking.mobile.security

object SecurityUtils {

    /**
     * Generic, non-vulnerable error message for login failures to prevent user enumeration attacks.
     */
    const val GENERIC_LOGIN_ERROR = "Invalid email or password. Please check your credentials and try again."

    /**
     * Sanitizes input strings by trimming whitespace and stripping unsafe control characters.
     */
    fun sanitizeInput(input: String?): String {
        if (input == null) return ""
        return input.trim()
            .replace("\u0000", "") // NUL
            .replace("\r", "")
    }

    /**
     * Validates email format basic syntax.
     */
    fun isValidEmail(email: String): Boolean {
        val sanitized = sanitizeInput(email)
        return android.util.Patterns.EMAIL_ADDRESS.matcher(sanitized).matches()
    }
}
