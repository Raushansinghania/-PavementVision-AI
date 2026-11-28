import base64
import io
import os
import time
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

import cv2
import numpy as np
from fastapi import FastAPI, File, HTTPException, UploadFile
from fastapi.responses import JSONResponse

app = FastAPI(
    title="PavementVision AI - Computer Vision Service",
    description=(
        "Road pavement defect detection microservice supporting trained YOLO models "
        "and an explicit OpenCV experimental computer vision pipeline when no trained "
        "YOLO weights are installed."
    ),
    version="1.0.0",
)

BASE_DIR = Path(__file__).resolve().parent
MODELS_DIR = BASE_DIR / "models"
DEFAULT_YOLO_PATH = Path(os.environ.get("YOLO_MODEL_PATH", str(MODELS_DIR / "pavement_yolo.pt")))

CATEGORY_MAP = {
    "pothole": "Pothole",
    "longitudinal_crack": "LongitudinalCrack",
    "longitudinalcrack": "LongitudinalCrack",
    "transverse_crack": "TransverseCrack",
    "transversecrack": "TransverseCrack",
    "alligator_crack": "AlligatorCrack",
    "alligatorcrack": "AlligatorCrack",
    "surface_deterioration": "SurfaceDeterioration",
    "surfacedeterioration": "SurfaceDeterioration",
    "road_patch": "RoadPatch",
    "roadpatch": "RoadPatch",
    "patch": "RoadPatch",
    "crack": "LongitudinalCrack",
}

CATEGORY_COLORS = {
    "Pothole": (40, 40, 235),               # Red (BGR)
    "LongitudinalCrack": (0, 140, 255),     # Orange
    "TransverseCrack": (0, 200, 255),       # Amber
    "AlligatorCrack": (180, 50, 230),       # Magenta
    "SurfaceDeterioration": (210, 140, 30), # Blue-teal
    "RoadPatch": (190, 180, 0),             # Cyan-teal
}


class ModelRegistry:
    def __init__(self) -> None:
        self.yolo_model: Optional[Any] = None
        self.model_name: str = "OpenCV-Experimental-Heuristic-v1"
        self.is_yolo_loaded: bool = False
        self.load_error: Optional[str] = None
        self._try_load_yolo()

    def _try_load_yolo(self) -> None:
        if not DEFAULT_YOLO_PATH.exists():
            self.load_error = f"No trained YOLO model found at {DEFAULT_YOLO_PATH.name}. Running OpenCV experimental heuristic mode."
            return
        try:
            from ultralytics import YOLO  # type: ignore

            self.yolo_model = YOLO(str(DEFAULT_YOLO_PATH))
            self.model_name = DEFAULT_YOLO_PATH.name
            self.is_yolo_loaded = True
            self.load_error = None
        except Exception as exc:
            self.yolo_model = None
            self.is_yolo_loaded = False
            self.load_error = f"YOLO model load skipped ({exc}). Using OpenCV experimental mode."


registry = ModelRegistry()


def _severity_from_metrics(category: str, area_pct: float, confidence: float) -> str:
    if category == "Pothole":
        if area_pct >= 3.5 or confidence >= 0.82:
            return "Critical"
        if area_pct >= 1.2:
            return "High"
        return "Medium"
    if category == "AlligatorCrack":
        if area_pct >= 5.0:
            return "Critical"
        if area_pct >= 2.0:
            return "High"
        return "Medium"
    if category in ("LongitudinalCrack", "TransverseCrack"):
        if area_pct >= 2.5:
            return "High"
        if area_pct >= 0.8:
            return "Medium"
        return "Low"
    if category == "SurfaceDeterioration":
        if area_pct >= 8.0:
            return "High"
        if area_pct >= 3.0:
            return "Medium"
        return "Low"
    # RoadPatch
    if area_pct >= 6.0:
        return "Medium"
    return "Low"


def _iou(box_a: Tuple[int, int, int, int], box_b: Tuple[int, int, int, int]) -> float:
    ax, ay, aw, ah = box_a
    bx, by, bw, bh = box_b
    x1 = max(ax, bx)
    y1 = max(ay, by)
    x2 = min(ax + aw, bx + bw)
    y2 = min(ay + ah, by + bh)
    inter = max(0, x2 - x1) * max(0, y2 - y1)
    if inter <= 0:
        return 0.0
    union = (aw * ah) + (bw * bh) - inter
    return inter / union if union > 0 else 0.0


def _nms_detections(detections: List[Dict[str, Any]], iou_threshold: float = 0.4) -> List[Dict[str, Any]]:
    sorted_dets = sorted(detections, key=lambda d: d["confidence"], reverse=True)
    kept: List[Dict[str, Any]] = []
    for det in sorted_dets:
        b = det["bbox"]
        box = (b["x"], b["y"], b["width"], b["height"])
        if all(_iou(box, (k["bbox"]["x"], k["bbox"]["y"], k["bbox"]["width"], k["bbox"]["height"])) < iou_threshold for k in kept):
            kept.append(det)
        if len(kept) >= 12:
            break
    return kept


def _run_opencv_experimental(image_bgr: np.ndarray) -> List[Dict[str, Any]]:
    """
    Experimental computer-vision heuristic pipeline using OpenCV.
    NOTE: This is NOT a trained neural-network defect detector; results are clearly
    marked as OPENCV_EXPERIMENTAL (is_verified_ai = False).
    """
    h, w = image_bgr.shape[:2]
    total_area = float(h * w)
    detections: List[Dict[str, Any]] = []

    gray = cv2.cvtColor(image_bgr, cv2.COLOR_BGR2GRAY)
    clahe = cv2.createCLAHE(clipLimit=2.2, tileGridSize=(8, 8))
    enhanced = clahe.apply(gray)
    blurred = cv2.GaussianBlur(enhanced, (5, 5), 0)

    # 1. Dark depression / pothole candidate detection via adaptive + Otsu dark mask
    mean_val = float(np.mean(blurred))
    dark_thresh = max(25, min(115, int(mean_val * 0.58)))
    _, dark_mask = cv2.threshold(blurred, dark_thresh, 255, cv2.THRESH_BINARY_INV)
    kernel_close = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))
    kernel_open = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))
    dark_mask = cv2.morphologyEx(dark_mask, cv2.MORPH_CLOSE, kernel_close)
    dark_mask = cv2.morphologyEx(dark_mask, cv2.MORPH_OPEN, kernel_open)

    contours, _ = cv2.findContours(dark_mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    min_pothole_area = max(350.0, total_area * 0.0025)
    max_region_area = total_area * 0.40

    for cnt in contours:
        area = cv2.contourArea(cnt)
        if area < min_pothole_area or area > max_region_area:
            continue
        x, y, bw, bh = cv2.boundingRect(cnt)
        # Skip extreme border margins (e.g., sky/trees at top 12% of photo)
        if y + bh * 0.5 < h * 0.12:
            continue
        aspect = max(bw, bh) / max(1, min(bw, bh))
        rect_area = float(bw * bh)
        extent = area / rect_area if rect_area > 0 else 0.0
        area_pct = round((rect_area / total_area) * 100.0, 2)

        roi_gray = enhanced[y : y + bh, x : x + bw]
        roi_edges = cv2.Canny(roi_gray, 50, 150)
        edge_density = float(np.count_nonzero(roi_edges)) / max(1.0, rect_area)

        if aspect < 2.6 and extent >= 0.35 and edge_density > 0.03:
            conf = round(min(0.84, 0.46 + extent * 0.25 + min(edge_density, 0.25) * 0.6), 3)
            detections.append(
                {
                    "category": "Pothole",
                    "confidence": conf,
                    "severity": _severity_from_metrics("Pothole", area_pct, conf),
                    "bbox": {"x": int(x), "y": int(y), "width": int(bw), "height": int(bh)},
                    "area_percentage": area_pct,
                    "description": f"OpenCV dark depression candidate (extent={extent:.2f}, edge_density={edge_density:.2f}).",
                }
            )
        elif extent >= 0.55 and area_pct >= 2.0:
            conf = round(min(0.76, 0.42 + extent * 0.28), 3)
            detections.append(
                {
                    "category": "RoadPatch",
                    "confidence": conf,
                    "severity": _severity_from_metrics("RoadPatch", area_pct, conf),
                    "bbox": {"x": int(x), "y": int(y), "width": int(bw), "height": int(bh)},
                    "area_percentage": area_pct,
                    "description": "OpenCV tonal patch / repaired asphalt region candidate.",
                }
            )

    # 2. Crack & alligator crack detection via morphological black-hat + Canny edges
    bh_kernel = cv2.getStructuringElement(cv2.MORPH_RECT, (15, 15))
    blackhat = cv2.morphologyEx(blurred, cv2.MORPH_BLACKHAT, bh_kernel)
    _, crack_mask = cv2.threshold(blackhat, 22, 255, cv2.THRESH_BINARY)
    crack_mask = cv2.dilate(crack_mask, cv2.getStructuringElement(cv2.MORPH_RECT, (3, 3)), iterations=1)

    crack_contours, _ = cv2.findContours(crack_mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    min_crack_len = max(24, int(min(w, h) * 0.06))

    for cnt in crack_contours:
        x, y, bw, bh = cv2.boundingRect(cnt)
        if y + bh * 0.5 < h * 0.12:
            continue
        if max(bw, bh) < min_crack_len:
            continue
        area = cv2.contourArea(cnt)
        rect_area = float(bw * bh)
        if rect_area > total_area * 0.38:
            continue
        area_pct = round((rect_area / total_area) * 100.0, 2)
        ratio_w_h = bw / max(1.0, float(bh))
        ratio_h_w = bh / max(1.0, float(bw))
        solidity = area / rect_area if rect_area > 0 else 0.0

        if ratio_w_h >= 2.3:
            category = "TransverseCrack"
            conf = round(min(0.81, 0.48 + min(ratio_w_h, 6.0) * 0.045), 3)
            desc = f"OpenCV horizontal linear discontinuity (W/H={ratio_w_h:.1f})."
        elif ratio_h_w >= 2.3:
            category = "LongitudinalCrack"
            conf = round(min(0.81, 0.48 + min(ratio_h_w, 6.0) * 0.045), 3)
            desc = f"OpenCV vertical linear discontinuity (H/W={ratio_h_w:.1f})."
        elif solidity < 0.45 and rect_area >= total_area * 0.012:
            category = "AlligatorCrack"
            conf = round(min(0.78, 0.45 + (1.0 - solidity) * 0.35), 3)
            desc = "OpenCV intersecting crack network cluster candidate."
        else:
            continue

        detections.append(
            {
                "category": category,
                "confidence": conf,
                "severity": _severity_from_metrics(category, area_pct, conf),
                "bbox": {"x": int(x), "y": int(y), "width": int(bw), "height": int(bh)},
                "area_percentage": area_pct,
                "description": desc,
            }
        )

    # 3. Surface deterioration / high-roughness check on lower pavement zone
    pavement_zone = enhanced[int(h * 0.35) :, :]
    lap_var = float(cv2.Laplacian(pavement_zone, cv2.CV_64F).var())
    if lap_var > 650.0 and len(detections) < 3:
        zx, zy = int(w * 0.15), int(h * 0.45)
        zw, zh = int(w * 0.70), int(h * 0.42)
        area_pct = round(((zw * zh) / total_area) * 100.0, 2)
        conf = round(min(0.72, 0.42 + min(lap_var / 2500.0, 0.28)), 3)
        detections.append(
            {
                "category": "SurfaceDeterioration",
                "confidence": conf,
                "severity": _severity_from_metrics("SurfaceDeterioration", area_pct, conf),
                "bbox": {"x": zx, "y": zy, "width": zw, "height": zh},
                "area_percentage": area_pct,
                "description": f"OpenCV high-texture aggregate roughness (Laplacian variance={lap_var:.0f}).",
            }
        )

    return _nms_detections(detections, iou_threshold=0.38)


def _run_yolo(image_bgr: np.ndarray) -> List[Dict[str, Any]]:
    h, w = image_bgr.shape[:2]
    total_area = float(h * w)
    results = registry.yolo_model.predict(image_bgr, conf=0.25, verbose=False)
    detections: List[Dict[str, Any]] = []
    for res in results:
        names = res.names
        if res.boxes is None:
            continue
        for box in res.boxes:
            cls_id = int(box.cls[0].item())
            raw_name = str(names.get(cls_id, "SurfaceDeterioration")).lower().replace(" ", "_")
            category = CATEGORY_MAP.get(raw_name, "SurfaceDeterioration")
            conf = round(float(box.conf[0].item()), 3)
            x1, y1, x2, y2 = [int(v) for v in box.xyxy[0].tolist()]
            bw = max(1, x2 - x1)
            bh = max(1, y2 - y1)
            area_pct = round(((bw * bh) / total_area) * 100.0, 2)
            detections.append(
                {
                    "category": category,
                    "confidence": conf,
                    "severity": _severity_from_metrics(category, area_pct, conf),
                    "bbox": {"x": x1, "y": y1, "width": bw, "height": bh},
                    "area_percentage": area_pct,
                    "description": f"YOLO detected {category} ({conf * 100:.1f}% confidence).",
                }
            )
    return detections


def _annotate_image(image_bgr: np.ndarray, detections: List[Dict[str, Any]], is_verified_ai: bool) -> str:
    annotated = image_bgr.copy()
    h, w = annotated.shape[:2]
    thickness = max(2, int(min(w, h) / 280))
    font_scale = max(0.45, min(0.85, min(w, h) / 900.0))

    for idx, det in enumerate(detections, start=1):
        b = det["bbox"]
        x, y, bw, bh = b["x"], b["y"], b["width"], b["height"]
        cat = det["category"]
        color = CATEGORY_COLORS.get(cat, (0, 255, 255))
        cv2.rectangle(annotated, (x, y), (x + bw, y + bh), color, thickness)

        label = f"#{idx} {cat} ({det['confidence'] * 100:.0f}%)"
        (tw, th), _ = cv2.getTextSize(label, cv2.FONT_HERSHEY_SIMPLEX, font_scale, 2)
        label_y = max(th + 8, y)
        cv2.rectangle(annotated, (x, label_y - th - 8), (x + tw + 10, label_y), color, -1)
        cv2.putText(
            annotated,
            label,
            (x + 5, label_y - 4),
            cv2.FONT_HERSHEY_SIMPLEX,
            font_scale,
            (255, 255, 255),
            2,
            cv2.LINE_AA,
        )

    # Top status banner so experimental OpenCV analysis is never confused with trained YOLO
    banner_h = max(32, int(h * 0.055))
    overlay = annotated.copy()
    banner_color = (22, 115, 50) if is_verified_ai else (18, 92, 185)
    cv2.rectangle(overlay, (0, 0), (w, banner_h), banner_color, -1)
    cv2.addWeighted(overlay, 0.82, annotated, 0.18, 0, annotated)

    banner_text = (
        f"VERIFIED YOLO AI DETECTION | {len(detections)} defect(s)"
        if is_verified_ai
        else f"EXPERIMENTAL OPENCV ANALYSIS (NO TRAINED YOLO MODEL) | {len(detections)} candidate(s)"
    )
    cv2.putText(
        annotated,
        banner_text,
        (12, int(banner_h * 0.68)),
        cv2.FONT_HERSHEY_SIMPLEX,
        max(0.45, min(0.75, w / 1100.0)),
        (255, 255, 255),
        2,
        cv2.LINE_AA,
    )

    ok, buffer = cv2.imencode(".jpg", annotated, [int(cv2.IMWRITE_JPEG_QUALITY), 90])
    if not ok:
        raise RuntimeError("Failed to encode annotated image.")
    return base64.b64encode(buffer.tobytes()).decode("ascii")


@app.get("/health")
def health() -> Dict[str, Any]:
    return {
        "status": "online",
        "analysis_mode": "YOLO_MODEL" if registry.is_yolo_loaded else "OPENCV_EXPERIMENTAL",
        "is_verified_ai": registry.is_yolo_loaded,
        "model_name": registry.model_name,
        "note": registry.load_error or "Trained YOLO model loaded and ready.",
    }


@app.post("/api/analyze")
async def analyze_image(file: UploadFile = File(...)) -> JSONResponse:
    started = time.perf_counter()
    raw = await file.read()
    if not raw:
        raise HTTPException(status_code=400, detail="Empty image payload.")

    arr = np.frombuffer(raw, dtype=np.uint8)
    image_bgr = cv2.imdecode(arr, cv2.IMREAD_COLOR)
    if image_bgr is None:
        raise HTTPException(status_code=400, detail="Unable to decode uploaded image.")

    h, w = image_bgr.shape[:2]
    if registry.is_yolo_loaded and registry.yolo_model is not None:
        detections = _run_yolo(image_bgr)
        mode = "YOLO_MODEL"
        is_verified = True
        disclaimer = f"Verified predictions from trained YOLO model ({registry.model_name})."
    else:
        detections = _run_opencv_experimental(image_bgr)
        mode = "OPENCV_EXPERIMENTAL"
        is_verified = False
        disclaimer = (
            "Experimental OpenCV computer-vision heuristic analysis. "
            "No trained YOLO model weights were found in MLService/models/. "
            "Verify findings with engineering review."
        )

    annotated_b64 = _annotate_image(image_bgr, detections, is_verified)
    elapsed_ms = round((time.perf_counter() - started) * 1000.0, 2)

    return JSONResponse(
        {
            "success": True,
            "analysis_mode": mode,
            "is_verified_ai": is_verified,
            "model_name": registry.model_name,
            "disclaimer": disclaimer,
            "image_width": int(w),
            "image_height": int(h),
            "processing_time_ms": elapsed_ms,
            "annotated_image_base64": annotated_b64,
            "detections": detections,
        }
    )


if __name__ == "__main__":
    import uvicorn

    uvicorn.run("app:app", host="127.0.0.1", port=8001, reload=False)
