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
    
    float minGroundDotProduct; // 点积

    Vector3 contatNormal; // 垂直于接触面的法线；当有多个接触面时表示平均的法线

    int jumpPhase;
    Rigidbody body;


    void OnValidate()
    {
        minGroundDotProduct = Mathf.Cos(maxGroundAngle * Mathf.Deg2Rad); // 角度转弧度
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


    int groundContactCount;
    bool OnGround => groundContactCount > 0;
    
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
        groundContactCount = 0;
        contatNormal = Vector3.zero;
    }

    void UpdateState()
    {
        velocity = body.velocity;
        if (OnGround)
        {
            jumpPhase = 0;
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
        if (OnGround | jumpPhase < maxAirJump)
        {
            jumpPhase += 1;
            float jumpSpeed = Mathf.Sqrt(- 2f * Physics.gravity.y * jumpHeight); // 自由落体公式反推速度
            float alignedSpeed = Vector3.Dot(velocity, contatNormal); // 计算法线方向的速度
            if (alignedSpeed > 0f)
            {
                jumpSpeed = Mathf.Max(jumpSpeed - alignedSpeed, 0f);
            }
            velocity += contatNormal * jumpSpeed;
        }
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

    void EvalueteCollision(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (normal.y >= minGroundDotProduct)
            {
                groundContactCount += 1;
                contatNormal += normal;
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
