package com.busbooking.mobile

import android.annotation.SuppressLint
import android.app.Activity
import android.content.Intent
import android.graphics.Bitmap
import android.os.Bundle
import android.view.View
import android.webkit.WebResourceRequest
import android.webkit.WebView
import android.webkit.WebViewClient
import android.widget.ProgressBar
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.busbooking.mobile.ui.base.BaseNetworkActivity
import com.google.android.material.button.MaterialButton

class ChapaCheckoutActivity : BaseNetworkActivity() {

    companion object {
        const val EXTRA_CHECKOUT_URL = "extra_checkout_url"
        const val EXTRA_RETURN_URL_PREFIX = "extra_return_url_prefix"
        const val EXTRA_TX_REF = "extra_tx_ref"
        const val EXTRA_PAYMENT_METHOD_LABEL = "extra_payment_method_label"
    }

    private var returnUrlPrefix: String = "https://busbooking.local/chapa-return"
    private var txRef: String = ""

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_chapa_checkout)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.chapaCheckoutRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val checkoutUrl = intent.getStringExtra(EXTRA_CHECKOUT_URL).orEmpty()
        returnUrlPrefix = intent.getStringExtra(EXTRA_RETURN_URL_PREFIX)
            ?.takeIf { it.isNotBlank() } ?: returnUrlPrefix
        txRef = intent.getStringExtra(EXTRA_TX_REF).orEmpty()

        if (checkoutUrl.isBlank() || txRef.isBlank()) {
            setResult(Activity.RESULT_CANCELED)
            finish()
            return
        }

        val methodLabel = intent.getStringExtra(EXTRA_PAYMENT_METHOD_LABEL)
            ?.takeIf { it.isNotBlank() } ?: "Chapa"

        findViewById<TextView>(R.id.tvChapaTxRef).text = "Method: $methodLabel · Ref: $txRef"

        findViewById<MaterialButton>(R.id.btnChapaCancel).setOnClickListener {
            setResult(Activity.RESULT_CANCELED)
            finish()
        }

        findViewById<MaterialButton>(R.id.btnChapaVerifyNow).setOnClickListener {
            completeAndVerify()
        }

        val progress = findViewById<ProgressBar>(R.id.chapaWebProgress)
        val webView = findViewById<WebView>(R.id.webViewChapa)
        webView.settings.javaScriptEnabled = true
        webView.settings.domStorageEnabled = true
        webView.settings.loadsImagesAutomatically = true

        webView.webViewClient = object : WebViewClient() {
            override fun onPageStarted(view: WebView?, url: String?, favicon: Bitmap?) {
                progress.visibility = View.VISIBLE
                if (url != null && url.startsWith(returnUrlPrefix, ignoreCase = true)) {
                    completeAndVerify()
                }
            }

            override fun onPageFinished(view: WebView?, url: String?) {
                progress.visibility = View.GONE
            }

            override fun shouldOverrideUrlLoading(view: WebView?, request: WebResourceRequest?): Boolean {
                val url = request?.url?.toString().orEmpty()
                if (url.startsWith(returnUrlPrefix, ignoreCase = true)) {
                    completeAndVerify()
                    return true
                }
                return false
            }
        }

        webView.loadUrl(checkoutUrl)
    }

    private fun completeAndVerify() {
        val result = Intent().putExtra(EXTRA_TX_REF, txRef)
        setResult(Activity.RESULT_OK, result)
        finish()
    }
}
