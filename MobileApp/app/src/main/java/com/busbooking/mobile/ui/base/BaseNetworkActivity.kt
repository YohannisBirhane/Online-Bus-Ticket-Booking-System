package com.busbooking.mobile.ui.base

import android.Manifest
import android.content.pm.PackageManager
import android.graphics.Color
import android.os.Build
import android.os.Bundle
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.FrameLayout
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.lifecycleScope
import androidx.lifecycle.repeatOnLifecycle
import com.busbooking.mobile.R
import com.busbooking.mobile.network.NetworkMonitor
import com.busbooking.mobile.notification.NotificationHelper
import com.busbooking.mobile.notification.NotificationPollWorker
import kotlinx.coroutines.launch

abstract class BaseNetworkActivity : AppCompatActivity() {

    private var bannerView: View? = null
    private var bannerText: TextView? = null
    private var wasOffline = false

    private val notificationPermissionLauncher =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { }

    protected fun setupNotificationsForDashboard() {
        NotificationHelper.createNotificationChannel(this)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS)
            != PackageManager.PERMISSION_GRANTED
        ) {
            notificationPermissionLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
        }
        NotificationPollWorker.schedule(this)
    }

    override fun onPostCreate(savedInstanceState: Bundle?) {
        super.onPostCreate(savedInstanceState)
        setupNetworkBanner()
        observeNetworkState()
    }

    private fun setupNetworkBanner() {
        val rootView = findViewById<ViewGroup>(android.R.id.content) ?: return

        bannerView = layoutInflater.inflate(R.layout.layout_network_banner, rootView, false)
        bannerText = bannerView?.findViewById(R.id.tvNetworkBannerText)

        val params = FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.WRAP_CONTENT
        ).apply {
            gravity = Gravity.TOP
        }

        rootView.addView(bannerView, params)
    }

    private fun observeNetworkState() {
        val networkMonitor = NetworkMonitor.getInstance(this)
        lifecycleScope.launch {
            repeatOnLifecycle(Lifecycle.State.STARTED) {
                networkMonitor.isOnline.collect { isOnline ->
                    updateNetworkBanner(isOnline)
                }
            }
        }
    }

    private fun updateNetworkBanner(isOnline: Boolean) {
        val banner = bannerView ?: return
        val text = bannerText ?: return

        if (!isOnline) {
            wasOffline = true
            banner.setBackgroundColor(Color.parseColor("#D32F2F")) // Red
            text.text = "⚠️ No internet connection. Please check your network or Airplane mode."
            banner.visibility = View.VISIBLE
        } else {
            if (wasOffline) {
                banner.setBackgroundColor(Color.parseColor("#388E3C")) // Green
                text.text = "✓ Internet connection restored"
                banner.visibility = View.VISIBLE
                banner.postDelayed({
                    banner.visibility = View.GONE
                }, 2500)
                wasOffline = false
            } else {
                banner.visibility = View.GONE
            }
        }
    }
}
