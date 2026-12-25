using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace Infrastructure.Input
{
  public interface IInputService
  {
    void Enable();
    void Disable();
    bool IsDisable { get; }
    
    bool IsMoving { get; }
    Vector2 MoveVector { get; }
    event Action<Vector2> OnMove;
  }

  public sealed class InputService : IInputService, IInitializable, IDisposable
  {
    private InputSystem_Actions _input;

    public bool IsDisable { get; private set; }
    
    public bool IsMoving { get; private set; }
    public Vector2 MoveVector { get; private set; }
    public event Action<Vector2> OnMove;

    public void Initialize()
    {
      _input = new InputSystem_Actions();
      _input.Player.Move.performed += OnMovePerformed;
      _input.Player.Move.canceled += OnMoveCanceled;
    }

    private void OnMoveCanceled(InputAction.CallbackContext obj)
    {
      IsMoving = false;
      OnMove?.Invoke(Vector2.zero);
    }

    private void OnMovePerformed(InputAction.CallbackContext obj)
    {
      IsMoving = true;
      MoveVector = obj.ReadValue<Vector2>();
      OnMove?.Invoke(MoveVector);
    }

    public void Enable()
    {
      _input.Enable();
      IsDisable = false;
    }

    public void Disable()
    {
      _input.Disable();
      IsDisable = true;
    }
    
    public void Dispose()
    {
      _input.Player.Move.performed -= OnMovePerformed;
      _input.Player.Move.canceled -= OnMoveCanceled;
      _input?.Dispose();
    }
  }
}