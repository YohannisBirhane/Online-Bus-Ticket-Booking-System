package com.busbooking.mobile

import com.busbooking.mobile.viewmodel.LoginField
import com.busbooking.mobile.viewmodel.LoginFormValidator
import org.junit.Assert.assertTrue
import org.junit.Test

class LoginFormValidatorTest {

    @Test
    fun acceptsEmailAndNonEmptyPassword() {
        assertTrue(LoginFormValidator.validate("hana@example.com", "anything").isEmpty())
    }

    @Test
    fun rejectsInvalidEmailAndEmptyPassword() {
        val errors = LoginFormValidator.validate("not-an-email", "")

        assertTrue(errors.containsKey(LoginField.EMAIL))
        assertTrue(errors.containsKey(LoginField.PASSWORD))
    }
}
