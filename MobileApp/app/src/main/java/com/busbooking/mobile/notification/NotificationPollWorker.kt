package com.busbooking.mobile.notification

import android.content.Context
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.NetworkType
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.security.SessionManager
import java.util.concurrent.TimeUnit

class NotificationPollWorker(
    appContext: Context,
    workerParams: WorkerParameters
) : CoroutineWorker(appContext, workerParams) {

    override suspend fun doWork(): Result {
        AuthSessionStore.init(applicationContext)
        val session = AuthSessionStore.session
            ?: SessionManager.getInstance(applicationContext).getSession()
            ?: return Result.success()

        if (!session.role.equals("Driver", ignoreCase = true) &&
            !session.role.equals("Passenger", ignoreCase = true)
        ) {
            return Result.success()
        }

        val repository = BookingRepository()
        val boardResult = repository.getNotifications(session.accessToken)
        boardResult.onSuccess { board ->
            NotificationHelper.dispatchNewNotifications(
                context = applicationContext,
                board = board,
                role = session.role
            )
        }
        return Result.success()
    }

    companion object {
        private const val WORK_NAME = "bus_booking_notification_poll"

        fun schedule(context: Context) {
            val constraints = Constraints.Builder()
                .setRequiredNetworkType(NetworkType.CONNECTED)
                .build()

            val request = PeriodicWorkRequestBuilder<NotificationPollWorker>(15, TimeUnit.MINUTES)
                .setConstraints(constraints)
                .build()

            WorkManager.getInstance(context.applicationContext).enqueueUniquePeriodicWork(
                WORK_NAME,
                ExistingPeriodicWorkPolicy.KEEP,
                request
            )
        }

        fun cancel(context: Context) {
            WorkManager.getInstance(context.applicationContext).cancelUniqueWork(WORK_NAME)
        }
    }
}
