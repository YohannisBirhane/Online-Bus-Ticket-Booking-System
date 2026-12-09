package com.busbooking.mobile.viewmodel

enum class LoginField {
    EMAIL,
    PASSWORD
}

object LoginFormValidator {
    private val emailPattern = Regex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]{2,}$")

    fun validate(email: String, password: String): Map<LoginField, String> {
        val errors = linkedMapOf<LoginField, String>()
        val cleanEmail = email.trim()

        if (cleanEmail.length > 254 || !emailPattern.matches(cleanEmail)) {
            errors[LoginField.EMAIL] = "Enter a valid email address."
        }

        if (password.isEmpty()) {
            errors[LoginField.PASSWORD] = "Enter your password."
        }

        return errors
    }
}
