package com.etiquetacalidad.app;

import android.content.Intent;
import android.net.Uri;
import android.nfc.NfcAdapter;
import android.os.Bundle;
import com.getcapacitor.BridgeActivity;

public class MainActivity extends BridgeActivity {

    // Al acercar una tarjeta con la app cerrada o en cualquier pantalla, Android entrega la dirección grabada en el
    // chip (https://<dominio>/t/T-0457). Se vuelve un enlace normal, con el número de serie del chip, para que la app
    // la abra igual que el QR y la lectura pueda detectar copias.
    @Override
    protected void onCreate(Bundle savedInstanceState) {
        comoEnlace(getIntent());
        super.onCreate(savedInstanceState);
    }

    @Override
    protected void onNewIntent(Intent intent) {
        comoEnlace(intent);
        super.onNewIntent(intent);
    }

    private static void comoEnlace(Intent intent) {
        if (intent == null || !NfcAdapter.ACTION_NDEF_DISCOVERED.equals(intent.getAction()) || intent.getData() == null) return;
        Uri.Builder enlace = intent.getData().buildUpon();
        byte[] chip = intent.getByteArrayExtra(NfcAdapter.EXTRA_ID);
        if (chip != null && chip.length > 0) {
            StringBuilder hex = new StringBuilder();
            for (byte b : chip) hex.append(String.format("%02X", b));
            enlace.appendQueryParameter("chip", hex.toString());
        }
        intent.setAction(Intent.ACTION_VIEW);
        intent.setData(enlace.build());
    }
}
