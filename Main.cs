using Godot;
using System;
using System.Collections.Generic;

public partial class Main : Node2D
{
	// Liên kết các Node từ Inspector
	private TileMapLayer _board;
	private TileMapLayer _currentPiece;
	private TileMapLayer _nextPiece;
	private Timer _fallTimer;
	private PauseMenu _pauseMenu;
	private Label _scoreLabel;
	private Label _gameOverLabel;
	private Button _newGameBtn;
	
	// Kích thước bàn cờ Tetris chuẩn
	private const int BOARD_WIDTH = 10;
	private const int BOARD_HEIGHT = 20;
	
	// Tọa độ hiện tại của khối gạch đang rơi trên lưới
	private Vector2I _piecePosition;
	private List<Vector2I> _currentCells = new List<Vector2I>();
	private string _currentShapeType;
	private string _nextShapeType;
	private int _currentAtlasId;
	private int _nextAtlasId;
	
	private List<string> _pieceBag = new List<string>();
	private Random _rng = new Random();
	
	private int _score;
	
	// Định nghĩa hình dáng 5 khối gạch
	private readonly Dictionary<string, List<Vector2I>> _shapes = new Dictionary<string, List<Vector2I>>()
	{
		{ "I", new List<Vector2I> {new Vector2I(-1, 0), new Vector2I(0, 0), new Vector2I(1, 0), new Vector2I(2, 0)} },
		{ "L", new List<Vector2I> { new Vector2I(0, -1), new Vector2I(0, -2), new Vector2I(0, 0), new Vector2I(1, 0) } },
		{ "R", new List<Vector2I> { new Vector2I(0, -1), new Vector2I(-1, 0), new Vector2I(0, 0), new Vector2I(-1, -1) } },
		{ "S", new List<Vector2I> { new Vector2I(0, -1), new Vector2I(-1, 0), new Vector2I(0, 0), new Vector2I(1, -1) } },
		{ "T", new List<Vector2I> { new Vector2I(0, -1), new Vector2I(-1, 0), new Vector2I(0, 0), new Vector2I(1, 0) } },
	};
	
	// Bổ sung màu sắc riêng biệt cho từng khối gạch
	private readonly Dictionary<string, int> _shapeColors = new Dictionary<string, int>()
	{
		{ "I", 0 }, { "L", 1 }, { "R", 2 }, { "S", 3 }, { "T", 4 }
	};
	
	public override void _Ready()
	{
		_board = GetNode<TileMapLayer>("Board");
		_currentPiece = GetNode<TileMapLayer>("CurrentPiece");
		_nextPiece = GetNode<TileMapLayer>("NextPiece");
		_fallTimer = GetNode<Timer>("DropTimer");
		_pauseMenu = GetNode<PauseMenu>("PauseMenu");
		_scoreLabel = GetNode<Label>("HUD/Score");
		_gameOverLabel = GetNode<Label>("HUD/GameOver");
		_newGameBtn = GetNode<Button>("HUD/NewGame");

		_fallTimer.Timeout += OnFallTimerTimeout;
		_pauseMenu.RestartRequested += StartNewGame;
		_newGameBtn.Pressed += OnNewGamePressed;
		
		// Khởi tạo khối gạch đầu tiên cho "Kế tiếp" trước khi vào game
		_nextShapeType = GetRandomShapeType();
		_nextAtlasId = _shapeColors[_nextShapeType];
		
		StartNewGame();
	}
	
	private void StartNewGame()
	{
		_score = 0;
		_board.Clear();
		_currentPiece.Clear();
		_gameOverLabel.Visible = false;
		_newGameBtn.Visible = false;
		GetTree().Paused = false;
		
		SpawnPiece();
	}
	
	// Tiến hành sinh một khối gạch mới ở đỉnh màn hình
	private void SpawnPiece()
	{
		// Chuyển khối gạch kế tiếp thành khối gạch hiện tại
		_currentShapeType = _nextShapeType;
		_currentAtlasId = _nextAtlasId;
		_currentCells = new List<Vector2I>(_shapes[_currentShapeType]);
		
		// Đặt tọa độ xuất phát cho khối gạch hiện tại ở giữa đỉnh bàn cờ
		_piecePosition = new Vector2I(BOARD_WIDTH / 2, 0);
		_nextShapeType = GetRandomShapeType();
		_nextAtlasId = _shapeColors[_nextShapeType];
		if(!CheckValidPosition(_piecePosition, _currentCells))
		{
			TriggerGameOver();
			return;
		}

		DrawPiece();
		DrawNextPiece();
	}
	
	private string GetRandomShapeType()
	{
		List<string> keys = new List<string>(_shapes.Keys);
		return keys[_rng.Next(keys.Count)];
	}
	
	// Vẽ khối gạch lên CurrentPiece
	private void DrawPiece()
	{
		_currentPiece.Clear();
		foreach (var cell in _currentCells)
		{
			Vector2I globalPos = _piecePosition + cell;
			// Vẽ lên TileMapLayer bằng SetCell (Tọa độ, Source ID của Atlas, Tọa độ ô trong Atlas ảnh)
			_currentPiece.SetCell(globalPos, 0, new Vector2I(_currentAtlasId, 0));
		}
	}
		
	private void DrawNextPiece()
	{
		_nextPiece.Clear();
		List<Vector2I> nextCells = new List<Vector2I>(_shapes[_nextShapeType]);
		foreach (var cell in nextCells)
		{
			_nextPiece.SetCell(cell, 0, new Vector2I(_nextAtlasId, 0));
		}
	}
	
	// Xử lý nút bấm dịch chuyển của người chơi
	public override void _Input(InputEvent @event)
	{
		if (@event.IsActionPressed("left")) TryMove(new Vector2I(-1, 0));
		if (@event.IsActionPressed("right")) TryMove(new Vector2I(1, 0));
		if (@event.IsActionPressed("down")) TryMove(new Vector2I(0, 1));
		if (@event.IsActionPressed("up")) RotatePiece(); // Nút mũi tên lên dùng để xoay gạch
	}
	
	private void OnFallTimerTimeout()
	{
		// Tự động rơi xuống sau mỗi chu kỳ Timer
		if (!TryMove(new Vector2I(0, 1)))
		{
			LockPiece(); // Không rơi được nữa thì khóa gạch vào Board
		}
	}
	
	private bool CheckValidPosition(Vector2I targetPosition, List<Vector2I> cells)
	{
		foreach (var cell in cells)
		{
			Vector2I checkPos = targetPosition + cell;
			
			// Chạm biên trái, phải hoặc đáy
			if (checkPos.X < 0 || checkPos.X >= BOARD_WIDTH || checkPos.Y >= BOARD_HEIGHT)
				return false;

			// Chạm vào gạch đã cố định ở BoardLayer
			if (_board.GetCellSourceId(checkPos) != -1)
				return false;
		}
		return true;
	}
	
	// Kiểm tra xem di chuyển có hợp lệ không (Không lọt ra ngoài tường, không đè gạch cũ)
	private bool TryMove(Vector2I direction)
	{
		Vector2I nextPos = _piecePosition + direction;
		if (CheckValidPosition(nextPos, _currentCells))
		{
			_piecePosition = nextPos;
			DrawPiece();
			return true;
		}
		return false;
	}
	
	// Xoay khối gạch 90 độ bằng ma trận xoay căn bản: (x, y) -> (-y, x)
	private void RotatePiece()
	{
		if (_currentAtlasId == 2) 
		{
			return;
		}
		List<Vector2I> rotatedCells = new List<Vector2I>();
		foreach (var cell in _currentCells)
		{
			rotatedCells.Add(new Vector2I(-cell.Y, cell.X));
		}

		// Danh sách các dịch chuyển thử nghiệm (Wall KickOffsets)
		Vector2I[] kickOffsets = new Vector2I[]
		{
			new Vector2I(0, 0),
			new Vector2I(-1, 0),
			new Vector2I(1, 0),
			new Vector2I(0, -1),
			new Vector2I(-2, 0),
			new Vector2I(2, 0),
			
		};

		// Duyệt qua từng offset xem vị trí nào giúp khối gạch xoay mà không bị kẹt
		foreach (Vector2I offset in kickOffsets)
		{
			Vector2I testPosition = _piecePosition + offset;

			if (TryRotate(rotatedCells, testPosition))
			{
				// Nếu tìm thấy vị trí hợp lệ, cập nhật tọa độ gốc và hình dáng mới
				_piecePosition = testPosition;
				_currentCells = rotatedCells;
				
				// Vẽ lại giao diện ngay lập tức
				DrawPiece();
				return; // Thoát hàm thành công, không cần thử các offset tiếp theo nữa
			}
		}
	}
	
	private bool TryRotate(List<Vector2I> cells, Vector2I targetPosition)
	{
		foreach (var cell in cells)
		{
			Vector2I globalPos = targetPosition + cell;

			// Kiểm tra biên trái, biên phải và biên dưới đáy của bàn cờ
			if (globalPos.X < 0 || globalPos.X >= BOARD_WIDTH || globalPos.Y >= BOARD_HEIGHT)
			{
				return false;
			}

			// Kiểm tra xem vị trí này có đè lên các khối gạch cũ đã khóa ở BoardLayer không
			if (globalPos.Y >= 0 && _board.GetCellSourceId(globalPos) != -1)
			{
				return false;
			}
		}
		return true;
	}
	
	// Khóa khối gạch hiện tại vào Board và xử lý ăn điểm
	private void LockPiece()
	{
		foreach (var cell in _currentCells)
		{
			Vector2I globalPos = _piecePosition + cell;
			_board.SetCell(globalPos, 0, new Vector2I(_currentAtlasId, 0));
		}
		
		_currentPiece.Clear();
		CheckLineClears();
		SpawnPiece();
	}
	
	// Kiểm tra và xóa hàng đã đầy
	private void CheckLineClears()
	{
		// Duyệt từ dưới đáy lên đỉnh (Hàng 19 lên 0)
		for (int y = BOARD_HEIGHT - 1; y >= 0; y--)
		{
			bool isLineFull = true;
			for (int x = 0; x < BOARD_WIDTH; x++)
			{
				if (_board.GetCellSourceId(new Vector2I(x, y)) == -1)
				{
					isLineFull = false;
					break;
				}
			}

			if (isLineFull)
			{
				DeleteLine(y);
				_score += 100;
				_scoreLabel.Text = "Score: " + _score.ToString();
				y++; // Kiểm tra lại hàng này một lần nữa sau khi các hàng trên tụt xuống
			}
		}
	}
	
	private void DeleteLine(int row)
	{
		// Di chuyển toàn bộ các hàng phía trên tụt xuống 1 ô
		for (int y = row; y > 0; y--)
		{
			for (int x = 0; x < BOARD_WIDTH; x++)
			{
				int sourceId = _board.GetCellSourceId(new Vector2I(x, y - 1));
				Vector2I atlasCoords = _board.GetCellAtlasCoords(new Vector2I(x, y - 1));
				_board.SetCell(new Vector2I(x, y), sourceId, atlasCoords);
			}
		}
		// Xóa sạch hàng trên cùng trống trải
		for (int x = 0; x < BOARD_WIDTH; x++)
		{
			_board.SetCell(new Vector2I(x, 0), -1);
		}
	}
	
	private void TriggerGameOver()
	{
		_currentPiece.Clear(); // Xóa khối gạch đang lơ lửng
		_gameOverLabel.Visible = true; // Hiện bảng thông báo thua cuộc
		_newGameBtn.Visible = true;
		GetTree().Paused = true;
	}
	
	private void OnNewGamePressed()
	{
		StartNewGame();
	}
}
