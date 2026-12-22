"""
SmartPark Companion AI ANPR Microservice (FastAPI + OpenCV + EasyOCR)
Run locally:
    pip install -r requirements.txt
    uvicorn main:app --host 127.0.0.1 --port 8001
"""
import base64
import re
import cv2
import numpy as np
import easyocr
from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel

app = FastAPI(title="SmartPark ANPR Vision Service", version="1.0.0")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

# Initialize EasyOCR reader once at startup (CPU mode by default; GPU optional)
reader = easyocr.Reader(["en"], gpu=False)
PLATE_REGEX = re.compile(r"[A-Z]{2,4}[-\s]?\d{2,4}")


class DetectRequest(BaseModel):
    imageBase64: str


@app.get("/health")
def health():
    return {"status": "ok", "engine": "Python OpenCV + EasyOCR"}


@app.post("/detect")
def detect_plate(req: DetectRequest):
    try:
        raw = req.imageBase64
        if "," in raw:
            raw = raw.split(",", 1)[1]
        img_bytes = base64.b64decode(raw)
        arr = np.frombuffer(img_bytes, dtype=np.uint8)
        img = cv2.imdecode(arr, cv2.IMREAD_COLOR)
        if img is None:
            raise ValueError("Invalid image data")

        # OpenCV preprocessing: grayscale -> bilateral denoise -> CLAHE contrast boost
        gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
        filtered = cv2.bilateralFilter(gray, 11, 17, 17)
        clahe = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8))
        enhanced = clahe.apply(filtered)

        results = reader.readtext(enhanced)
        best_plate = ""
        best_conf = 0.0

        for _, text, conf in results:
            cleaned = text.upper().strip()
            match = PLATE_REGEX.search(cleaned)
            if match and conf > best_conf:
                best_plate = re.sub(r"\s+", "-", match.group(0))
                best_conf = float(conf)

        # Fallback: take highest-confidence alphanumeric string if strict regex missed
        if not best_plate and results:
            _, text, conf = max(results, key=lambda r: r[2])
            best_plate = re.sub(r"[^A-Z0-9-]", "", text.upper())[:12]
            best_conf = float(conf)

        return {
            "plate": best_plate,
            "confidence": round(best_conf, 3),
            "engine": "Python OpenCV + EasyOCR",
        }
    except Exception as ex:
        raise HTTPException(status_code=400, detail=str(ex))
