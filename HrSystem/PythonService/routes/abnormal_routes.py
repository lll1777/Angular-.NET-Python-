from fastapi import APIRouter, HTTPException, Depends
from pydantic import BaseModel
from typing import List, Optional, Dict, Any
from datetime import date, datetime
from services.abnormal_detection import AbnormalDetectionService

router = APIRouter()

class AbnormalDetectionRequest(BaseModel):
    attendance_records: List[Dict[str, Any]]
    shift_schedules: List[Dict[str, Any]]
    employee_profiles: List[Dict[str, Any]]

class TurnoverRiskRequest(BaseModel):
    employee_data: List[Dict[str, Any]]
    attendance_history: List[Dict[str, Any]]
    salary_history: List[Dict[str, Any]]

class AbnormalDetectionResponse(BaseModel):
    employee_id: str
    employee_name: str
    date: datetime
    abnormal_type: str
    description: str
    confidence: float
    details: Dict[str, Any]

class TurnoverRiskResponse(BaseModel):
    employee_id: str
    employee_name: str
    department: str
    position: str
    risk_score: float
    risk_level: str
    factors: List[Dict[str, Any]]
    prediction_date: str

def get_abnormal_service():
    return AbnormalDetectionService()

@router.post("/detect", response_model=List[AbnormalDetectionResponse])
async def detect_abnormalities(
    request: AbnormalDetectionRequest,
    service: AbnormalDetectionService = Depends(get_abnormal_service)
):
    try:
        results = service.detect_abnormalities(
            request.attendance_records,
            request.shift_schedules,
            request.employee_profiles
        )
        
        return [
            AbnormalDetectionResponse(
                employee_id=r.employee_id,
                employee_name=r.employee_name,
                date=r.date,
                abnormal_type=r.abnormal_type.value,
                description=r.description,
                confidence=r.confidence,
                details=r.details
            )
            for r in results
        ]
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"异常检测失败: {str(e)}")

@router.post("/detect/{employee_id}", response_model=List[AbnormalDetectionResponse])
async def detect_employee_abnormalities(
    employee_id: str,
    request: AbnormalDetectionRequest,
    service: AbnormalDetectionService = Depends(get_abnormal_service)
):
    try:
        filtered_records = [r for r in request.attendance_records if r.get('employee_id') == employee_id]
        filtered_schedules = [s for s in request.shift_schedules if s.get('employee_id') == employee_id]
        filtered_employees = [e for e in request.employee_profiles if e.get('id') == employee_id]
        
        results = service.detect_abnormalities(
            filtered_records,
            filtered_schedules,
            filtered_employees
        )
        
        return [
            AbnormalDetectionResponse(
                employee_id=r.employee_id,
                employee_name=r.employee_name,
                date=r.date,
                abnormal_type=r.abnormal_type.value,
                description=r.description,
                confidence=r.confidence,
                details=r.details
            )
            for r in results
        ]
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"员工异常检测失败: {str(e)}")

@router.post("/turnover-risk", response_model=List[TurnoverRiskResponse])
async def predict_turnover_risk(
    request: TurnoverRiskRequest,
    service: AbnormalDetectionService = Depends(get_abnormal_service)
):
    try:
        results = service.detect_turnover_risk(
            request.employee_data,
            request.attendance_history,
            request.salary_history
        )
        
        return [TurnoverRiskResponse(**r) for r in results]
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"人员流失预测失败: {str(e)}")

@router.get("/statistics/summary")
async def get_abnormal_statistics(
    request: AbnormalDetectionRequest,
    service: AbnormalDetectionService = Depends(get_abnormal_service)
):
    try:
        results = service.detect_abnormalities(
            request.attendance_records,
            request.shift_schedules,
            request.employee_profiles
        )
        
        stats = {
            "total_abnormal": len(results),
            "by_type": {},
            "confidence_distribution": {
                "high": 0,
                "medium": 0,
                "low": 0
            }
        }
        
        for r in results:
            ab_type = r.abnormal_type.value
            if ab_type not in stats["by_type"]:
                stats["by_type"][ab_type] = 0
            stats["by_type"][ab_type] += 1
            
            if r.confidence >= 0.8:
                stats["confidence_distribution"]["high"] += 1
            elif r.confidence >= 0.5:
                stats["confidence_distribution"]["medium"] += 1
            else:
                stats["confidence_distribution"]["low"] += 1
        
        return stats
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"统计分析失败: {str(e)}")
