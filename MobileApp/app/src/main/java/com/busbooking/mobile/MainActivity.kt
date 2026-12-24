package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import androidx.activity.enableEdgeToEdge
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.ui.base.BaseNetworkActivity
import com.google.android.material.button.MaterialButton

class MainActivity : BaseNetworkActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()

        AuthSessionStore.init(applicationContext)

        val existingSession = AuthSessionStore.session
        if (existingSession != null) {
            when (existingSession.role.lowercase()) {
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
                "ticket officer" -> {
                    startActivity(Intent(this, TicketOfficerDashboardActivity::class.java))
                    finish()
                    return
                }
            }
        }

        setContentView(R.layout.activity_main)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.main)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        findViewById<MaterialButton>(R.id.btnUnifiedLogin).setOnClickListener {
            startActivity(Intent(this, LoginActivity::class.java))
        }

        findViewById<MaterialButton>(R.id.btnOpenSignUpMain).setOnClickListener {
            startActivity(Intent(this, SignUpActivity::class.java))
        }
    }
}
