package com.busbooking.mobile.adapter

import android.graphics.Color
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.TextView
import androidx.core.content.ContextCompat
import androidx.recyclerview.widget.DiffUtil
import androidx.recyclerview.widget.ListAdapter
import androidx.recyclerview.widget.RecyclerView
import com.busbooking.mobile.R
import com.busbooking.mobile.model.PassengerManifestEntry
import com.google.android.material.button.MaterialButton

class PassengerManifestAdapter(
    private val onToggleBoarded: (PassengerManifestEntry) -> Unit
) : ListAdapter<PassengerManifestEntry, PassengerManifestAdapter.PassengerViewHolder>(DiffCallback) {

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): PassengerViewHolder {
        val view = LayoutInflater.from(parent.context)
            .inflate(R.layout.item_passenger_manifest, parent, false)
        return PassengerViewHolder(view, onToggleBoarded)
    }

    override fun onBindViewHolder(holder: PassengerViewHolder, position: Int) {
        holder.bind(getItem(position))
    }

    class PassengerViewHolder(
        itemView: View,
        private val onToggleBoarded: (PassengerManifestEntry) -> Unit
    ) : RecyclerView.ViewHolder(itemView) {

        private val tvSeatBadge: TextView = itemView.findViewById(R.id.tvSeatBadge)
        private val tvStatusBadge: TextView = itemView.findViewById(R.id.tvStatusBadge)
        private val tvPassengerName: TextView = itemView.findViewById(R.id.tvPassengerName)
        private val tvPassengerPhone: TextView = itemView.findViewById(R.id.tvPassengerPhone)
        private val tvTicketNumber: TextView = itemView.findViewById(R.id.tvTicketNumber)
        private val btnToggleBoarded: MaterialButton = itemView.findViewById(R.id.btnToggleBoarded)

        fun bind(passenger: PassengerManifestEntry) {
            val context = itemView.context
            tvSeatBadge.text = context.getString(R.string.seat_number_format, passenger.seatNumber)
            tvPassengerName.text = passenger.fullName
            tvPassengerPhone.text = passenger.phoneNumber
            tvTicketNumber.text = context.getString(R.string.ticket_number_format, passenger.ticketNumber)

            if (passenger.isBoarded) {
                tvStatusBadge.text = context.getString(R.string.status_boarded)
                tvStatusBadge.background = ContextCompat.getDrawable(context, R.drawable.bg_status_boarded)
                tvStatusBadge.setTextColor(ContextCompat.getColor(context, R.color.brand_teal))
                btnToggleBoarded.text = context.getString(R.string.mark_as_pending)
            } else {
                tvStatusBadge.text = context.getString(R.string.status_pending)
                tvStatusBadge.background = ContextCompat.getDrawable(context, R.drawable.bg_status_pending)
                tvStatusBadge.setTextColor(Color.parseColor("#D84315"))
                btnToggleBoarded.text = context.getString(R.string.mark_as_boarded)
            }

            btnToggleBoarded.setOnClickListener {
                onToggleBoarded(passenger)
            }
        }
    }

    companion object {
        private val DiffCallback = object : DiffUtil.ItemCallback<PassengerManifestEntry>() {
            override fun areItemsTheSame(
                oldItem: PassengerManifestEntry,
                newItem: PassengerManifestEntry
            ): Boolean {
                return oldItem.ticketNumber == newItem.ticketNumber && oldItem.seatNumber == newItem.seatNumber
            }

            override fun areContentsTheSame(
                oldItem: PassengerManifestEntry,
                newItem: PassengerManifestEntry
            ): Boolean {
                return oldItem == newItem
            }
        }
    }
}
