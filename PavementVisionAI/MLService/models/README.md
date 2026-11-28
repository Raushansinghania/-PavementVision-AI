# Trained YOLO Model Directory

Place your trained YOLOv8 / YOLO11 pavement defect detection weights here as:

- `pavement_yolo.pt` (recommended default)

Expected class names (or mapped in `app.py`):
- `0`: `Pothole`
- `1`: `LongitudinalCrack`
- `2`: `TransverseCrack`
- `3`: `AlligatorCrack`
- `4`: `SurfaceDeterioration`
- `5`: `RoadPatch`

When `pavement_yolo.pt` is present and `ultralytics` is installed, `MLService/app.py` automatically switches from `OPENCV_EXPERIMENTAL` mode to `YOLO_MODEL` mode (`is_verified_ai = true`).
