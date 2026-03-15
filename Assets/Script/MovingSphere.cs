using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(Rigidbody))]
public class MovingSphere : MonoBehaviour
{
    [SerializeField, Range(0f, 100f)]
    float maxSpeed = 10f;

    [SerializeField, Range(0f, 100f)]
    float maxAcceleration = 10f;

    [SerializeField, Range(0f, 100f)]
    float airMaxAcceleration = 1f;

    [SerializeField, Range(0f, 10f)]
    float jumpHeight = 2f;

    [SerializeField, Range(0, 5)]
    int maxAirJump = 2;

    [SerializeField, Range(0f, 90f)]
    float maxGroundAngle = 25f; // 控制接触地面的判定————多大的角度可以判定为接触地面
    float maxStairsAngle = 50f; // 控制接触地面的判定————多大的角度可以判定为接触斜坡
    
    [SerializeField, Range(0f, 100f)]
    float maxSnapSpeed = 100f; // 当速度足够快时，物体碰到一些小台阶是会直接飞出去的，增加这个配置项来做限制
    [SerializeField, Min(0f)]
    float probeDistance = 1f; // 当物体离地超过一定距离时，不应该被限制运动，这个值没有固定的最大值
    [SerializeField]
    LayerMask probeMask = -1, stairMask = -1; // 控制物体可以被判定为地面的过滤器/会被射线检测
    float minGroundDotProduct, minStairsDotProduct; // 点积

    int stepsSinceLastGrounded, stepsSinceLastJump = 0; // 记录距离上一次接触地面经过了多少次Update，用于判定是否浮空
    Vector3 contatNormal, steepNormal; // 垂直于接触面的法线；当有多个接触面时表示平均的法线

    int jumpPhase;
    Rigidbody body;

    float GetMinDot(int layer)
    {
        return (stairMask & (1 << layer)) == 0 ? minGroundDotProduct : minStairsDotProduct;
    }
    void OnValidate()
    {
        minGroundDotProduct = Mathf.Cos(maxGroundAngle * Mathf.Deg2Rad); // 角度转弧度
        minStairsDotProduct = MathF.Cos(maxStairsAngle * Mathf.Deg2Rad); 
    }
    void Awake()
    {
        body = GetComponent<Rigidbody>();
        OnValidate();
    }
    // [SerializeField]
    // Rect allowedArea = new Rect(-4.5f, -4.5f, 9f, 9f);

    // [SerializeField, Range(0f, 1f)]
    // float bounciness = 0.5f;

    Vector3 velocity;
    Vector3 desiredVelocity;
    bool desiredJump;


    int groundContactCount, steepContactCount;
    bool OnGround => groundContactCount > 0;
    bool OnSteep => steepContactCount > 0;
    
    void Update()
    {   
        // 控制移动
        Vector2 playerInput;
        playerInput.x = Input.GetAxis("Horizontal");
        playerInput.y = Input.GetAxis("Vertical");
        playerInput = Vector2.ClampMagnitude(playerInput, 1f);
        
        desiredVelocity = new Vector3(playerInput.x, 0f, playerInput.y) * maxSpeed;

        // 控制跳跃
        desiredJump |= Input.GetButton("Jump");
    }

    void FixedUpdate()
    {
        UpdateState();
        AdjustVelocity();
        if (desiredJump)
        {
            desiredJump = false;
            Jump();
        }
        
        body.velocity = velocity;
        ClearState();
    }

    void ClearState()
    {
        groundContactCount = steepContactCount = 0;
        contatNormal = steepNormal = Vector3.zero;

    }

    // 判定是否位于地面上方，用于实现类似于着地的效果（实际上没有着地， 只是稍微离开了地面接触），只在离开地面接触时，才执行这个函数
    bool SnapToGround()
    {
        if (stepsSinceLastGrounded > 1 || stepsSinceLastJump <= 2) // 检查计数器大于1，意味着物体完全处于离地状态，当stepsSinceLastGrounded == 1 并且Lost Grounded时，才不会被这里的if return掉，此时进行后续判定是否符合"着地"的判定，当stepsSinceLastGrounded大于1时，表示此时完全浮空了。
        {
            return false;
        }
        float speed = velocity.magnitude;
        if (speed > maxSnapSpeed)
        {
            return false; // 速度太快了，让他飞
        }

        if (!Physics.Raycast(body.position, Vector3.down, out RaycastHit hit, probeDistance, probeMask)) // 判定是否浮空
        {
            return false;
        }

        if (hit.normal.y < GetMinDot(hit.collider.gameObject.layer)) // 射线法线的竖直分量判定是否可以被视为接触到平面
        {
            return false;
        }
        // 这里需要将物体的速度向下抵消，使物体继续贴着地面移动
        groundContactCount = 1;
        contatNormal = hit.normal;
        float dot = Vector3.Dot(velocity, hit.normal);
        if (dot > 0f)
        {
            velocity = (velocity - hit.normal * dot).normalized * speed; // 抵消掉竖直方向上的动量    
        }
        
        return true;
    }
    void UpdateState()
    {
        stepsSinceLastGrounded += 1; // 每次更新状态默认会加一，指距离上一次判顶着地后经过了一次Update
        stepsSinceLastJump += 1;
        velocity = body.velocity;
        if (OnGround || SnapToGround() || CheckSteepContacts())
        {
            stepsSinceLastGrounded = 0; // 判定为着地时重置掉计数器
            if (stepsSinceLastJump > 1)
            {
                jumpPhase = 0;   
            }
            
            if (groundContactCount > 0)
            {
                contatNormal.Normalize();    
            }
        }
        else
        {
            contatNormal = Vector3.up;
        }
    }

    void Jump()
    {
        Vector3 jumpDirection;
        if (OnGround)
        {
            jumpDirection = contatNormal;
        }
        else if (OnSteep)
        {
            jumpDirection = steepNormal;
            jumpPhase = 0;
        }
        else if (maxAirJump > 0 && jumpPhase <= maxAirJump)
        {
            if (jumpPhase == 0)
            {
                jumpPhase = 1;
            }
            jumpDirection = contatNormal;
        }
        else
        {
            return;
        }
        // if (OnGround | jumpPhase < maxAirJump)
        // {
        stepsSinceLastJump = 0;
        jumpPhase += 1;
        float jumpSpeed = Mathf.Sqrt(- 2f * Physics.gravity.y * jumpHeight); // 自由落体公式反推速度
        jumpDirection = (jumpDirection + Vector3.up).normalized; // 在多段跳时往上偏移一点位移
        float alignedSpeed = Vector3.Dot(velocity, jumpDirection); // 计算法线方向的速度
        if (alignedSpeed > 0f)
        {
            jumpSpeed = Mathf.Max(jumpSpeed - alignedSpeed, 0f);
        }
        velocity += jumpDirection * jumpSpeed;
        // }
    }

    void OnCollisionEnter(Collision collision)
    {
        // onGround = true;
        EvalueteCollision(collision);
    }

    // void OnCollisionExit(Collision collision)
    // {
    //     onGround = false;
    // }

    void OnCollisionStay(Collision collision)
    {
        // onGround = true;
        EvalueteCollision(collision);
    }

    bool CheckSteepContacts()
    {
        if (steepContactCount > 1)
        {
            steepNormal.Normalize();
            if (steepNormal.y >= minGroundDotProduct)
            {
                groundContactCount = 1;
                contatNormal = steepNormal;
                return true;
            }
        }
        return false;
    }

    void EvalueteCollision(Collision collision)
    {
        float minDot = GetMinDot(collision.gameObject.layer);
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (normal.y >= minDot)
            {
                groundContactCount += 1;
                contatNormal += normal;

            }else if (normal.y > -0.01f) // 极端陡峭的斜坡
            {
                steepContactCount += 1;
                steepNormal += normal;
            }
        }
    }

    Vector3 ProjectOnContactPlane(Vector3 vector)
    {
        return vector - contatNormal * Vector3.Dot(vector, contatNormal);
    }

    void AdjustVelocity()
    {
        Vector3 xAxis = ProjectOnContactPlane(Vector3.right).normalized;
        Vector3 zAxis = ProjectOnContactPlane(Vector3.forward).normalized;

        float currentX = Vector3.Dot(velocity, xAxis);
        float currentZ = Vector3.Dot(velocity, zAxis);

        float acceleration = OnGround ? maxAcceleration : airMaxAcceleration;
        float maxSpeedChange = acceleration * Time.deltaTime;

        float newX = Mathf.MoveTowards(currentX, desiredVelocity.x, maxSpeedChange);
        float newZ = Mathf.MoveTowards(currentZ, desiredVelocity.z, maxSpeedChange);

        velocity += xAxis * (newX - currentX) + zAxis * (newZ - currentZ);
    }
}
