package com.busbooking.mobile.viewmodel

enum class SignUpField {
    FULL_NAME,
    EMAIL,
    PHONE,
    PASSWORD,
    CONFIRM_PASSWORD
}

object SignUpFormValidator {
    private val emailPattern = Regex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]{2,}$")
    private val phonePattern = Regex("^\\+?[0-9]{7,19}$")

    fun validate(
        fullName: String,
        email: String,
        phone: String,
        password: String,
        confirmPassword: String
    ): Map<SignUpField, String> {
        val errors = linkedMapOf<SignUpField, String>()
        val name = fullName.trim()
        val cleanEmail = email.trim()
        val cleanPhone = normalizePhone(phone)

        if (name.length !in 2..100 || name.any {
                !it.isLetter() && Character.getType(it) != Character.NON_SPACING_MARK.toInt() &&
                    it !in " .'-"
            }
        ) {
            errors[SignUpField.FULL_NAME] = "Enter your full name (2–100 characters)."
        }

        if (cleanEmail.length > 254 || !emailPattern.matches(cleanEmail)) {
            errors[SignUpField.EMAIL] = "Enter a valid email address."
        }

        if (!phonePattern.matches(cleanPhone)) {
            errors[SignUpField.PHONE] = "Enter a valid phone number with 7–20 digits."
        }

        if (password.length !in 8..128 ||
            password.none(Char::isLetter) ||
            password.none(Char::isDigit)
        ) {
            errors[SignUpField.PASSWORD] = "Use 8–128 characters with at least one letter and one number."
        }

        if (confirmPassword != password) {
            errors[SignUpField.CONFIRM_PASSWORD] = "Passwords do not match."
        }

        return errors
    }

    fun normalizePhone(phone: String): String =
        phone.trim().filter { it.isDigit() || it == '+' }
}
