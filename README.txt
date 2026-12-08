KneeGuard - projecte RAIA (UPC)

Requisits
- Ollama amb el model llama3.2
- Python 3.12 amb: scikit-learn==1.6.1 pandas numpy joblib fastapi uvicorn openai streamlit plotly requests
  (py -3.12 -m pip install scikit-learn==1.6.1 pandas numpy joblib fastapi uvicorn openai streamlit plotly requests)
- Unity 6000.6.4f1 amb el mòdul Android Build Support (Android SDK & NDK Tools i OpenJDK)

1. Servidor
   - Obrir Ollama
   - A la carpeta xat_ia: py -3.12 -m uvicorn api:app --host 0.0.0.0 --port 8000 --reload
   - Proves: http://127.0.0.1:8000/docs

2. Streamlit
   - A la carpeta xat_ia: py -3.12 -m streamlit run app.py

3. App Android (Unity)
   - Unity Hub > Add > Add project from disk > la carpeta que conté Assets, Packages i ProjectSettings
   - Obrir Assets/Scenes/SampleScene i prémer Play (Game View en vertical, per exemple 1080x1920)
   - Sense servidor l'app passa sola a mode demo (Assets/Resources/jugadores_demo.json)
   - Al mòbil: tocar l'indicador de connexió i escriure la IP del portàtil (ipconfig > Adreça IPv4).
     El mòbil i el portàtil han d'estar a la mateixa xarxa Wi-Fi.
   - APK: File > Build Profiles > Android > Switch Platform > Build
