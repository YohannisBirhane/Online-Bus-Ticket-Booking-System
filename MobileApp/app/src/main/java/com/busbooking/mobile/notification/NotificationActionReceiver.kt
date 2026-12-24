package com.busbooking.mobile.notification

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.widget.Toast
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.security.SessionManager
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch

class NotificationActionReceiver : BroadcastReceiver() {

    override fun onReceive(context: Context, intent: Intent) {
        if (intent.action != ACTION_MARK_READ) return

        val notificationId = intent.getLongExtra(EXTRA_NOTIFICATION_ID, -1L)
        if (notificationId == -1L) return

        NotificationHelper.cancelNotification(context, notificationId.toInt())
        Toast.makeText(context, "Notification marked as read", Toast.LENGTH_SHORT).show()

        val appContext = context.applicationContext
        AuthSessionStore.init(appContext)
        val token = AuthSessionStore.session?.accessToken
            ?: SessionManager.getInstance(appContext).getSession()?.accessToken
            ?: return

        val pendingResult = goAsync()
        val repository = BookingRepository()
        CoroutineScope(Dispatchers.IO).launch {
            try {
                repository.markNotificationRead(token, notificationId)
            } finally {
                pendingResult.finish()
            }
        }
    }

    companion object {
        const val ACTION_MARK_READ = "com.busbooking.mobile.ACTION_MARK_NOTIFICATION_READ"
        const val EXTRA_NOTIFICATION_ID = "extra_notification_id"
    }
}
