package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

data class NotificationItem(
    @SerializedName("notificationId") val notificationId: Long,
    @SerializedName("title") val title: String,
    @SerializedName("message") val message: String,
    @SerializedName("notificationType") val notificationType: String,
    @SerializedName("isRead") val isRead: Boolean,
    @SerializedName("createdAt") val createdAt: String
)

data class TripFeedbackItem(
    @SerializedName("feedbackId") val feedbackId: Long,
    @SerializedName("tripId") val tripId: Long,
    @SerializedName("passengerName") val passengerName: String,
    @SerializedName("rating") val rating: Int,
    @SerializedName("comment") val comment: String?,
    @SerializedName("createdAt") val createdAt: String
)

data class SubmitFeedbackRequest(
    @SerializedName("rating") val rating: Int,
    @SerializedName("comment") val comment: String?
)
