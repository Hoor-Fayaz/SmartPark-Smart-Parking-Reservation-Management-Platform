# SmartPark Python ANPR Vision Service (OpenCV + EasyOCR)

Optional high-accuracy companion microservice for the **ANPR Video Studio** (`/Anpr`).
When running on `http://127.0.0.1:8001`, the web app automatically uses **OpenCV + EasyOCR** for license plate detection. If this service is stopped, the web app seamlessly falls back to built-in browser **Tesseract.js OCR**.

## Setup & Run
```powershell
cd anpr_service
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn main:app --host 127.0.0.1 --port 8001
```
