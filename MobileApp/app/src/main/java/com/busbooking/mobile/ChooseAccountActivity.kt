package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import androidx.appcompat.app.AppCompatActivity
import com.google.android.material.button.MaterialButton

class ChooseAccountActivity : AppCompatActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_choose_account)

        findViewById<MaterialButton>(R.id.btnPassengerLogin).setOnClickListener {
            openLogin(MainActivity.ROLE_PASSENGER)
        }
        findViewById<MaterialButton>(R.id.btnDriverLogin).setOnClickListener {
            openLogin(MainActivity.ROLE_DRIVER)
        }
    }

    private fun openLogin(roleName: String) {
        startActivity(
            Intent(this, MainActivity::class.java)
                .putExtra(MainActivity.EXTRA_EXPECTED_ROLE, roleName)
        )
    }
}
