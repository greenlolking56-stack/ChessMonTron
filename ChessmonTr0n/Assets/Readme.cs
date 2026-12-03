//1.Introduction & Objective

//This game is args mixture of chess and tron as tron was my original goal while our brief is based on tabletop so what better than mixing them
//the Players goal is to use the light cycle to knock out other npcs as is what happens in tron but getting all 5 lives knocked out means you lose and winning is knocking out your enemies
//My main inspiritation was gift from above before we had the brief i woke up with the goal in mind to make a tron inspired game using light cycles so i had to adjust it to match the brief hence the chess pieces and board


//2. Gameplay & Player Feedback 

//The main loop of the game is to knock out your opponents and keep moving and steering avoid walls and trails all while not losing your 5 lives
//the speed is a static that increases as time alive increases
//the risk of this is moving to quickly while trying to avoid all obstacles dying cause your speed to reset to the base and you need to last longer to keep going
//the feedback the player gets is a countdown before you start the hud, iframes when you lose a life, haptics for hitting walls or losing lives, win and lose texts


//3. VR Implementation 

//The rig is using XR Origin tracked headset and controllers
//i used thumbstick steering cause the 90 degree turns was like hell to use just making such quick turns you couldnt keep up it just wasnt worth keeping around the vr was also a really fun way to play if i had more skill with working with it i would probably add an ability to have a button toggle a 3rd person pov


//4. Technical Achievement 

//The NPC was probably my favourite techinical part as they just use detections for walls which includes the light trails and turns away every 0.15 seconds making them difficult and increasing the cooldown on this turning can be used as a diffculty slider

//5. Content & Creativity 

//What makes it original is the fact i merged 2 existing things into one in a way never seen before and can easily be augmented to fit any additions like items and such 
//I use assets from free models i found such as the pawn pieces and the chessboard aswell as the menacing monarchs staring at them(inspired by gorn)


//6. Version Control 

//GitHub was the main way i used verison control with regular pushes and pulls help me keep track between systems to keep the game managed

//8. Reflection & Future Improvements 

//I'd want to add more features such replay button, items, and a difficulty slider to keep the challenge while also adding power ups i feel it'd make a fun experience 