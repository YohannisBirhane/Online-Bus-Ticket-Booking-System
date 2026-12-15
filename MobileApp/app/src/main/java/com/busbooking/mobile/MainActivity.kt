package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.busbooking.mobile.data.AuthSessionStore
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView

class MainActivity : AppCompatActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()

        val existingSession = AuthSessionStore.session
        if (existingSession != null) {
            when (existingSession.role?.lowercase()) {
                "driver" -> {
                    startActivity(Intent(this, DriverDashboardActivity::class.java))
                    finish()
                    return
                }
                "passenger" -> {
                    startActivity(Intent(this, PassengerDashboardActivity::class.java))
                    finish()
                    return
                }
                "lineupmanager" -> {
                    startActivity(Intent(this, LineupManagerDashboardActivity::class.java))
                    finish()
                    return
                }
            }
        }

        setContentView(R.layout.activity_main)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.main)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        findViewById<MaterialButton>(R.id.btnPassengerLogin).setOnClickListener {
            openLogin("Passenger")
        }
        findViewById<MaterialCardView>(R.id.cardPassengerChoice).setOnClickListener {
            openLogin("Passenger")
        }

        findViewById<MaterialButton>(R.id.btnDriverLogin).setOnClickListener {
            openLogin("Driver")
        }
        findViewById<MaterialCardView>(R.id.cardDriverChoice).setOnClickListener {
            openLogin("Driver")
        }

        findViewById<MaterialButton>(R.id.btnLineupManagerLogin).setOnClickListener {
            openLogin("LineupManager")
        }
        findViewById<MaterialCardView>(R.id.cardLineupManagerChoice).setOnClickListener {
            openLogin("LineupManager")
        }
    }

    private fun openLogin(role: String) {
        val intent = Intent(this, LoginActivity::class.java).apply {
            putExtra(LoginActivity.EXTRA_TARGET_ROLE, role)
        }
        startActivity(intent)
    }
}
