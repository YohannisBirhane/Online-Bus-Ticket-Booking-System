package com.busbooking.mobile.notification

import android.Manifest
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.media.AudioAttributes
import android.media.RingtoneManager
import android.os.Build
import androidx.core.app.ActivityCompat
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import com.busbooking.mobile.DriverDashboardActivity
import com.busbooking.mobile.PassengerDashboardActivity
import com.busbooking.mobile.R
import com.busbooking.mobile.model.NotificationBoardResponse
import com.busbooking.mobile.model.NotificationResponse

object NotificationHelper {

    const val EXTRA_NAVIGATE_TO_NOTIFICATIONS = "navigate_to_notifications"

    private const val CHANNEL_ID = "bus_booking_notifications_v2"
    private const val CHANNEL_NAME = "Bus Booking Updates"
    private const val CHANNEL_DESC = "Notifications for bus bookings, trip updates, and station lineups"
    private const val PREFS_NAME = "bus_booking_notification_prefs"
    private const val KEY_SHOWN_IDS = "shown_notification_ids"
    private const val KEY_INITIALIZED = "notifications_initialized"

    fun createNotificationChannel(context: Context) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val soundUri = RingtoneManager.getDefaultUri(RingtoneManager.TYPE_NOTIFICATION)
            val audioAttributes = AudioAttributes.Builder()
                .setUsage(AudioAttributes.USAGE_NOTIFICATION)
                .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
                .build()

            val channel = NotificationChannel(
                CHANNEL_ID,
                CHANNEL_NAME,
                NotificationManager.IMPORTANCE_HIGH
            ).apply {
                description = CHANNEL_DESC
                enableVibration(true)
                enableLights(true)
                lockscreenVisibility = Notification.VISIBILITY_PUBLIC
                setSound(soundUri, audioAttributes)
            }
            val manager = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
            manager.createNotificationChannel(channel)
        }
    }

    fun showNotification(
        context: Context,
        notificationId: Long,
        title: String,
        message: String,
        role: String = "Passenger"
    ) {
        createNotificationChannel(context)

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            if (ActivityCompat.checkSelfPermission(
                    context,
                    Manifest.permission.POST_NOTIFICATIONS
                ) != PackageManager.PERMISSION_GRANTED
            ) {
                return
            }
        }

        val targetActivity = if (role.equals("Driver", ignoreCase = true)) {
            DriverDashboardActivity::class.java
        } else {
            PassengerDashboardActivity::class.java
        }

        val openIntent = Intent(context, targetActivity).apply {
            flags = Intent.FLAG_ACTIVITY_SINGLE_TOP or Intent.FLAG_ACTIVITY_CLEAR_TOP or Intent.FLAG_ACTIVITY_NEW_TASK
            putExtra(EXTRA_NAVIGATE_TO_NOTIFICATIONS, true)
        }
        val openPendingIntent = PendingIntent.getActivity(
            context,
            notificationId.toInt(),
            openIntent,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )

        val markReadIntent = Intent(context, NotificationActionReceiver::class.java).apply {
            action = NotificationActionReceiver.ACTION_MARK_READ
            putExtra(NotificationActionReceiver.EXTRA_NOTIFICATION_ID, notificationId)
        }
        val markReadPendingIntent = PendingIntent.getBroadcast(
            context,
            (notificationId + 100000).toInt(),
            markReadIntent,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )

        val builder = NotificationCompat.Builder(context, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_nav_notifications)
            .setContentTitle(title)
            .setContentText(message)
            .setStyle(NotificationCompat.BigTextStyle().bigText(message))
            .setPriority(NotificationCompat.PRIORITY_HIGH)
            .setCategory(NotificationCompat.CATEGORY_MESSAGE)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .setDefaults(NotificationCompat.DEFAULT_ALL)
            .setAutoCancel(true)
            .setContentIntent(openPendingIntent)
            .addAction(0, "Mark as Read", markReadPendingIntent)
            .addAction(0, "Open", openPendingIntent)

        val notificationManager = NotificationManagerCompat.from(context)
        try {
            notificationManager.notify(notificationId.toInt(), builder.build())
        } catch (_: SecurityException) {
            // Permission not granted
        }
    }

    /**
     * Shows system heads-up/drawer notifications for unread notifications that have not been
     * shown on this device yet, returning the list of newly alerted items.
     */
    fun dispatchNewNotifications(
        context: Context,
        board: NotificationBoardResponse,
        role: String
    ): List<NotificationResponse> {
        val prefs = context.applicationContext.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
        val initialized = prefs.getBoolean(KEY_INITIALIZED, false)
        val shownIds = prefs.getStringSet(KEY_SHOWN_IDS, emptySet())?.toMutableSet() ?: mutableSetOf()

        val unshownUnread = board.notifications.filter {
            !it.isRead && it.notificationId.toString() !in shownIds
        }

        // On first load after sign-in, surface only the newest unread notification to avoid flooding the tray.
        val toShow = if (!initialized) unshownUnread.take(1) else unshownUnread

        toShow.reversed().forEach { item ->
            showNotification(
                context = context,
                notificationId = item.notificationId,
                title = item.title,
                message = item.message,
                role = role
            )
        }

        board.notifications.forEach { shownIds.add(it.notificationId.toString()) }
        prefs.edit()
            .putBoolean(KEY_INITIALIZED, true)
            .putStringSet(KEY_SHOWN_IDS, shownIds)
            .apply()

        return toShow
    }

    fun clearShownHistory(context: Context) {
        context.applicationContext
            .getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
            .edit()
            .clear()
            .apply()
    }

    fun cancelNotification(context: Context, id: Int) {
        val notificationManager = NotificationManagerCompat.from(context)
        notificationManager.cancel(id)
    }
}
