package com.busbooking.mobile.ui.components

import android.content.Context
import android.view.LayoutInflater
import android.widget.CheckBox
import androidx.appcompat.app.AlertDialog
import com.busbooking.mobile.R
import com.busbooking.mobile.security.SessionManager
import com.google.android.material.button.MaterialButton

object GuideDialogHelper {

    fun showGuideIfNeeded(context: Context, forceShow: Boolean = false) {
        val sessionManager = SessionManager.getInstance(context)
        if (!forceShow && sessionManager.hasSeenGuide()) {
            return
        }

        val dialogView = LayoutInflater.from(context).inflate(R.layout.dialog_app_guide, null)
        val cbDontShow = dialogView.findViewById<CheckBox>(R.id.cbDontShowAgain)
        val btnGotIt = dialogView.findViewById<MaterialButton>(R.id.btnGotIt)

        val dialog = AlertDialog.Builder(context)
            .setView(dialogView)
            .setCancelable(true)
            .create()

        btnGotIt.setOnClickListener {
            if (cbDontShow.isChecked) {
                sessionManager.setHasSeenGuide(true)
            }
            dialog.dismiss()
        }

        dialog.show()
    }
}
