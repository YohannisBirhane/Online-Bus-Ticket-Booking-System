package com.busbooking.mobile

import com.busbooking.mobile.viewmodel.SignUpField
import com.busbooking.mobile.viewmodel.SignUpFormValidator
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class SignUpFormValidatorTest {

    @Test
    fun acceptsValidPassengerDetails() {
        val errors = SignUpFormValidator.validate(
            fullName = "Hana Tesfaye",
            email = "hana@example.com",
            phone = "911234567",
            password = "BusTrip123",
            confirmPassword = "BusTrip123"
        )

        assertTrue(errors.isEmpty())
        assertEquals("+251911234567", SignUpFormValidator.normalizePhone("911234567"))
    }

    @Test
    fun reportsInvalidEmailPhoneAndMismatchedPasswords() {
        val errors = SignUpFormValidator.validate(
            fullName = "Hana Tesfaye",
            email = "not-an-email",
            phone = "abc",
            password = "BusTrip123",
            confirmPassword = "Different123"
        )

        assertTrue(errors.containsKey(SignUpField.EMAIL))
        assertTrue(errors.containsKey(SignUpField.PHONE))
        assertTrue(errors.containsKey(SignUpField.CONFIRM_PASSWORD))
    }

    @Test
    fun rejectsWeakPasswordAndInvalidName() {
        val errors = SignUpFormValidator.validate(
            fullName = "A",
            email = "hana@example.com",
            phone = "0911234567",
            password = "short",
            confirmPassword = "short"
        )

        assertTrue(errors.containsKey(SignUpField.FULL_NAME))
        assertTrue(errors.containsKey(SignUpField.PHONE))
        assertTrue(errors.containsKey(SignUpField.PASSWORD))
    }
}
