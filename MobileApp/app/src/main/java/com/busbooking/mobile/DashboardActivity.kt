package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.google.android.material.button.MaterialButton

class DashboardActivity : AppCompatActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_dashboard)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.dashboardRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val fullName = intent.getStringExtra(EXTRA_FULL_NAME).orEmpty()
        val roleName = intent.getStringExtra(EXTRA_ROLE_NAME).orEmpty()
        val roleCopy = when (roleName.lowercase()) {
            "passenger" -> R.string.passenger_dashboard_message
            "driver" -> R.string.driver_dashboard_message
            "admin" -> R.string.admin_dashboard_message
            else -> R.string.default_dashboard_message
        }

        findViewById<TextView>(R.id.tvDashboardWelcome).text =
            getString(R.string.dashboard_welcome, fullName)
        findViewById<TextView>(R.id.tvDashboardRole).text =
            getString(R.string.dashboard_role, roleName.replaceFirstChar { it.uppercase() })
        findViewById<TextView>(R.id.tvDashboardMessage).setText(roleCopy)

        findViewById<MaterialButton>(R.id.btnLogout).setOnClickListener {
            startActivity(Intent(this, MainActivity::class.java))
            finish()
        }
    }

    companion object {
        const val EXTRA_FULL_NAME = "com.busbooking.mobile.extra.FULL_NAME"
        const val EXTRA_ROLE_NAME = "com.busbooking.mobile.extra.ROLE_NAME"
    }
}
