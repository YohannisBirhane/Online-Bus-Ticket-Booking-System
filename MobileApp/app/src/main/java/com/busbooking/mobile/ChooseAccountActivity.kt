package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.google.android.material.card.MaterialCardView

class ChooseAccountActivity : AppCompatActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_choose_account)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.chooseAccountRoot)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, 0, systemBars.right, systemBars.bottom)
            insets
        }

        findViewById<MaterialCardView>(R.id.cardPassengerLogin).setOnClickListener {
            openLogin(MainActivity.ROLE_PASSENGER)
        }
        findViewById<MaterialCardView>(R.id.cardDriverLogin).setOnClickListener {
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
